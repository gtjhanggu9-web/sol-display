import CoreMedia
import CoreVideo
import Flutter
import UIKit
import VideoToolbox

/// Decodes the PC's Annex B H.264 stream via Apple VideoToolbox straight onto a Flutter texture.
final class VideoPlugin: NSObject, FlutterTexture {
    private let registry: FlutterTextureRegistry
    private let methods: FlutterMethodChannel
    private let frames: FlutterBasicMessageChannel
    private let queue = DispatchQueue(label: "com.solstudio.solDisplay.video", qos: .userInteractive)

    private var textureId: Int64 = -1
    private var latestBuffer: CVPixelBuffer?
    private let bufferLock = NSLock()

    private var formatDesc: CMVideoFormatDescription?
    private var session: VTDecompressionSession?
    private var sps: Data?
    private var pps: Data?
    private var needKey = true
    private var renderedCount: Int64 = 0

    init(messenger: FlutterBinaryMessenger, registry: FlutterTextureRegistry) {
        self.registry = registry
        self.methods = FlutterMethodChannel(name: "sol/video", binaryMessenger: messenger)
        self.frames = FlutterBasicMessageChannel(
            name: "sol/frames",
            binaryMessenger: messenger,
            codec: FlutterBinaryCodec.sharedInstance()
        )
        super.init()

        methods.setMethodCallHandler { [weak self] call, result in
            guard let self = self else { return }
            switch call.method {
            case "start":
                let args = call.arguments as? [String: Any]
                let w = args?["width"] as? Int ?? 0
                let h = args?["height"] as? Int ?? 0
                guard (16...8192).contains(w), (16...8192).contains(h) else {
                    result(FlutterError(code: "size", message: "Unsupported video size", details: nil))
                    return
                }
                self.start(result: result)
            case "stop":
                self.stop()
                result(nil)
            case "rendered":
                self.queue.async { [weak self] in
                    let count = self?.renderedCount ?? 0
                    DispatchQueue.main.async { result(count) }
                }
            case "deviceName":
                result(UIDevice.current.name)
            default:
                result(FlutterMethodNotImplemented)
            }
        }

        frames.setMessageHandler { [weak self] message, reply in
            guard let self = self,
                  let typed = message as? FlutterStandardTypedData,
                  typed.data.count >= 18 else {
                reply(Self.answer(0))
                return
            }
            let packet = typed.data
            self.queue.async {
                let ok = self.decode(packet: packet)
                DispatchQueue.main.async { reply(Self.answer(ok ? 1 : 0)) }
            }
        }
    }

    private static func answer(_ v: UInt8) -> FlutterStandardTypedData {
        FlutterStandardTypedData(bytes: Data([v]))
    }

    private func start(result: @escaping FlutterResult) {
        DispatchQueue.main.async {
            UIApplication.shared.isIdleTimerDisabled = true
            if self.textureId < 0 {
                self.textureId = self.registry.register(self)
            }
            let id = self.textureId
            self.queue.async {
                self.resetDecoder()
                DispatchQueue.main.async { result(id) }
            }
        }
    }

    private func stop() {
        DispatchQueue.main.async {
            UIApplication.shared.isIdleTimerDisabled = false
            if self.textureId >= 0 {
                self.registry.unregisterTexture(self.textureId)
                self.textureId = -1
            }
        }
        queue.async {
            self.resetDecoder()
            self.bufferLock.lock()
            self.latestBuffer = nil
            self.bufferLock.unlock()
        }
    }

    func copyPixelBuffer() -> Unmanaged<CVPixelBuffer>? {
        bufferLock.lock()
        let buf = latestBuffer
        bufferLock.unlock()
        guard let pixelBuffer = buf else { return nil }
        return Unmanaged.passRetained(pixelBuffer)
    }

    private func resetDecoder() {
        if let s = session {
            VTDecompressionSessionInvalidate(s)
            session = nil
        }
        formatDesc = nil
        sps = nil
        pps = nil
        needKey = true
    }

    private func decode(packet: Data) -> Bool {
        let isKey = packet[0] == 1
        if needKey && !isKey { return false }

        // Timestamp is big-endian int64 microseconds at offset 9..17
        var tsRaw: Int64 = 0
        for i in 0..<8 {
            tsRaw = (tsRaw << 8) | Int64(packet[9 + i])
        }
        let nalus = splitAnnexB(packet.subdata(in: 17..<packet.count))
        if nalus.isEmpty { return false }

        var formatChanged = false
        var vclNalus: [Data] = []
        for nalu in nalus {
            guard let first = nalu.first else { continue }
            let type = first & 0x1F
            if type == 7 {
                if sps != nalu { sps = nalu; formatChanged = true }
            } else if type == 8 {
                if pps != nalu { pps = nalu; formatChanged = true }
            } else if type == 5 || type == 1 {
                vclNalus.append(nalu)
            }
        }

        if formatChanged || session == nil {
            guard let s = sps, let p = pps, rebuildSession(sps: s, pps: p) else {
                needKey = true
                return false
            }
        }

        guard !vclNalus.isEmpty, let activeSession = session, let desc = formatDesc else {
            return !needKey
        }

        var avcc = Data()
        for nalu in vclNalus {
            var len = UInt32(nalu.count).bigEndian
            withUnsafeBytes(of: &len) { avcc.append(contentsOf: $0) }
            avcc.append(nalu)
        }

        var blockBuffer: CMBlockBuffer?
        let total = avcc.count
        let statusAlloc = CMBlockBufferCreateWithMemoryBlock(
            allocator: kCFAllocatorDefault,
            memoryBlock: nil,
            blockLength: total,
            blockAllocator: kCFAllocatorDefault,
            customBlockSource: nil,
            offsetToData: 0,
            dataLength: total,
            flags: 0,
            blockBufferOut: &blockBuffer
        )
        guard statusAlloc == kCMBlockBufferNoErr, let block = blockBuffer else {
            needKey = true
            return false
        }
        let statusCopy = avcc.withUnsafeBytes { ptr -> OSStatus in
            guard let base = ptr.baseAddress else { return -1 }
            return CMBlockBufferReplaceDataBytes(
                with: base,
                blockBuffer: block,
                offsetIntoDestination: 0,
                dataLength: total
            )
        }
        guard statusCopy == kCMBlockBufferNoErr else {
            needKey = true
            return false
        }

        var sampleBuffer: CMSampleBuffer?
        var timing = CMSampleTimingInfo(
            duration: CMTime.invalid,
            presentationTimeStamp: CMTime(value: tsRaw, timescale: 1_000_000),
            decodeTimeStamp: CMTime.invalid
        )
        var sampleSize = total
        let statusSample = CMSampleBufferCreateReady(
            allocator: kCFAllocatorDefault,
            dataBuffer: block,
            formatDescription: desc,
            sampleCount: 1,
            sampleTimingEntryCount: 1,
            sampleTimingArray: &timing,
            sampleSizeEntryCount: 1,
            sampleSizeArray: &sampleSize,
            sampleBufferOut: &sampleBuffer
        )
        guard statusSample == noErr, let sample = sampleBuffer else {
            needKey = true
            return false
        }

        var flagsOut = VTDecodeInfoFlags()
        let decodeStatus = VTDecompressionSessionDecodeFrame(
            activeSession,
            sampleBuffer: sample,
            flags: [],
            infoFlagsOut: &flagsOut
        ) { [weak self] status, _, imageBuffer, _, _ in
            guard let self = self, status == noErr, let pixelBuffer = imageBuffer else { return }
            self.bufferLock.lock()
            self.latestBuffer = pixelBuffer
            self.bufferLock.unlock()
            self.renderedCount += 1
            let tid = self.textureId
            if tid >= 0 {
                DispatchQueue.main.async { self.registry.textureFrameAvailable(tid) }
            }
        }

        if decodeStatus != noErr {
            resetDecoder()
            return false
        }
        needKey = false
        return true
    }

    private func rebuildSession(sps: Data, pps: Data) -> Bool {
        if let old = session {
            VTDecompressionSessionInvalidate(old)
            session = nil
        }
        formatDesc = nil

        var desc: CMVideoFormatDescription?
        let status = sps.withUnsafeBytes { spsPtr -> OSStatus in
            pps.withUnsafeBytes { ppsPtr -> OSStatus in
                guard let sBase = spsPtr.baseAddress?.assumingMemoryBound(to: UInt8.self),
                      let pBase = ppsPtr.baseAddress?.assumingMemoryBound(to: UInt8.self) else {
                    return -1
                }
                let pointers: [UnsafePointer<UInt8>] = [sBase, pBase]
                let sizes: [Int] = [sps.count, pps.count]
                return CMVideoFormatDescriptionCreateFromH264ParameterSets(
                    allocator: kCFAllocatorDefault,
                    parameterSetCount: 2,
                    parameterSetPointers: pointers,
                    parameterSetSizes: sizes,
                    nalUnitHeaderLength: 4,
                    formatDescriptionOut: &desc
                )
            }
        }
        guard status == noErr, let validDesc = desc else { return false }

        let attrs: [CFString: Any] = [
            kCVPixelBufferPixelFormatTypeKey: kCVPixelFormatType_32BGRA,
            kCVPixelBufferIOSurfacePropertiesKey: [:] as CFDictionary,
        ]
        var created: VTDecompressionSession?
        let vtStatus = VTDecompressionSessionCreate(
            allocator: kCFAllocatorDefault,
            formatDescription: validDesc,
            decoderSpecification: nil,
            imageBufferAttributes: attrs as CFDictionary,
            outputCallback: nil,
            decompressionSessionOut: &created
        )
        guard vtStatus == noErr, let validSession = created else { return false }
        VTSessionSetProperty(validSession, key: kVTDecompressionPropertyKey_RealTime, value: kCFBooleanTrue)
        formatDesc = validDesc
        session = validSession
        return true
    }

    private func splitAnnexB(_ data: Data) -> [Data] {
        var result: [Data] = []
        let bytes = [UInt8](data)
        let n = bytes.count
        var i = 0
        var start = -1
        while i + 2 < n {
            if bytes[i] == 0 && bytes[i + 1] == 0 {
                var scLen = 0
                if bytes[i + 2] == 1 {
                    scLen = 3
                } else if i + 3 < n && bytes[i + 2] == 0 && bytes[i + 3] == 1 {
                    scLen = 4
                }
                if scLen > 0 {
                    if start >= 0 && i > start {
                        result.append(Data(bytes[start..<i]))
                    }
                    i += scLen
                    start = i
                    continue
                }
            }
            i += 1
        }
        if start >= 0 && start < n {
            result.append(Data(bytes[start..<n]))
        }
        return result
    }
}
