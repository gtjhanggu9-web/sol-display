package com.solstudio.sol_display

import android.media.MediaCodec
import android.media.MediaFormat
import android.os.Build
import android.os.Handler
import android.os.HandlerThread
import android.os.Looper
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.BasicMessageChannel
import io.flutter.plugin.common.BinaryCodec
import io.flutter.plugin.common.MethodChannel
import io.flutter.view.TextureRegistry
import java.nio.ByteBuffer
import java.util.concurrent.atomic.AtomicLong

/** Decodes the PC's H.264 stream in hardware straight onto a Flutter texture. */
class VideoPlugin(engine: FlutterEngine, private val keepScreenOn: (Boolean) -> Unit) {
    private val textures = engine.renderer
    private val main = Handler(Looper.getMainLooper())
    private val thread = HandlerThread("sol-video").apply { start() }
    private val worker = Handler(thread.looper)
    private val methods = MethodChannel(engine.dartExecutor.binaryMessenger, "sol/video")
    private val frames = BasicMessageChannel(engine.dartExecutor.binaryMessenger, "sol/frames", BinaryCodec.INSTANCE)

    private var producer: TextureRegistry.SurfaceProducer? = null
    private val rendered = AtomicLong()

    // Used only on the worker thread.
    private var codec: MediaCodec? = null
    private var width = 0
    private var height = 0
    private var needKey = true
    private val info = MediaCodec.BufferInfo()

    init {
        methods.setMethodCallHandler { call, result ->
            when (call.method) {
                "start" -> {
                    val w = call.argument<Int>("width") ?: 0
                    val h = call.argument<Int>("height") ?: 0
                    if (w !in 16..8192 || h !in 16..8192) {
                        result.error("size", "Unsupported video size", null)
                    } else {
                        start(w, h, result)
                    }
                }
                "stop" -> { stop(); result.success(null) }
                "rendered" -> result.success(rendered.get())
                "deviceName" -> result.success(Build.MODEL)
                else -> result.notImplemented()
            }
        }
        // Reply: 1 = accepted, 0 = the decoder needs a key frame.
        frames.setMessageHandler { message, reply ->
            if (message == null || message.remaining() < 18) { reply.reply(answer(0)); return@setMessageHandler }
            // The engine's buffer is only valid during this call.
            val copy = ByteBuffer.allocateDirect(message.remaining()).apply { put(message); flip() }
            worker.post {
                val ok = decode(copy)
                main.post { reply.reply(answer(if (ok) 1 else 0)) }
            }
        }
    }

    private fun answer(v: Int): ByteBuffer = ByteBuffer.allocateDirect(1).apply { put(v.toByte()) }

    private fun start(w: Int, h: Int, result: MethodChannel.Result) {
        val p = producer ?: textures.createSurfaceProducer().also {
            producer = it
            it.setCallback(object : TextureRegistry.SurfaceProducer.Callback {
                override fun onSurfaceAvailable() { worker.post { reopen() } }
                override fun onSurfaceCleanup() { worker.post { release() } }
            })
        }
        p.setSize(w, h)
        keepScreenOn(true)
        worker.post {
            width = w
            height = h
            val ok = reopen()
            main.post { if (ok) result.success(p.id()) else result.error("codec", "Decoder unavailable", null) }
        }
    }

    private fun reopen(): Boolean {
        release()
        val surface = producer?.surface ?: return false
        if (width == 0) return false
        val created = MediaCodec.createDecoderByType(MediaFormat.MIMETYPE_VIDEO_AVC)
        return try {
            val format = MediaFormat.createVideoFormat(MediaFormat.MIMETYPE_VIDEO_AVC, width, height)
            format.setInteger(MediaFormat.KEY_PRIORITY, 0)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) format.setInteger(MediaFormat.KEY_LOW_LATENCY, 1)
            created.configure(format, surface, null, 0)
            created.start()
            codec = created
            true
        } catch (e: Exception) {
            created.release()
            false
        }
    }

    private fun decode(packet: ByteBuffer): Boolean {
        val c = codec ?: return false
        val key = packet.get().toInt() == 1
        packet.long // sequence
        val timestamp = packet.long
        if (needKey && !key) return false
        return try {
            drain(c, 0)
            val index = c.dequeueInputBuffer(20_000)
            val input = if (index >= 0) c.getInputBuffer(index) else null
            if (input == null || input.capacity() < packet.remaining()) {
                if (index >= 0) c.queueInputBuffer(index, 0, 0, timestamp, 0)
                needKey = true
                return false
            }
            val size = packet.remaining()
            input.clear()
            input.put(packet)
            c.queueInputBuffer(index, 0, size, timestamp, 0)
            needKey = false
            drain(c, 8_000)
            true
        } catch (e: IllegalStateException) {
            reopen()
            false
        }
    }

    /** Shows only the newest decoded picture so a slow phone never falls behind. */
    private fun drain(c: MediaCodec, firstWaitUs: Long) {
        var newest = -1
        var wait = firstWaitUs
        while (true) {
            val i = c.dequeueOutputBuffer(info, wait)
            if (i >= 0) {
                if (newest >= 0) c.releaseOutputBuffer(newest, false)
                newest = i
                wait = 0
            } else if (i == MediaCodec.INFO_TRY_AGAIN_LATER) {
                break
            }
        }
        if (newest >= 0) {
            c.releaseOutputBuffer(newest, true)
            rendered.incrementAndGet()
            main.post { producer?.scheduleFrame() }
        }
    }

    private fun release() {
        needKey = true
        codec?.let { runCatching { it.stop() }; it.release() }
        codec = null
    }

    private fun stop() {
        keepScreenOn(false)
        val p = producer
        producer = null
        worker.post {
            release()
            main.post { p?.release() }
        }
    }

    fun dispose() {
        methods.setMethodCallHandler(null)
        frames.setMessageHandler(null)
        stop()
        thread.quitSafely()
    }
}
