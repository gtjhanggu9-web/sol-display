import 'dart:async';

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../net/pc_connection.dart';

/// Shows the PC display full screen and sends touches back when the PC allows it.
class DisplayScreen extends StatefulWidget {
  const DisplayScreen({super.key, required this.connection});
  final PcConnection connection;

  @override
  State<DisplayScreen> createState() => DisplayScreenState();
}

class DisplayScreenState extends State<DisplayScreen> {
  static const _video = MethodChannel('sol/video');
  static const _frames = BasicMessageChannel<ByteData?>('sol/frames', BinaryCodec());

  int? _texture;
  Size _size = const Size(16, 9);
  int? _latency;
  int _starting = 0;
  bool _bar = true;
  bool _keyRequested = false;

  // One finger drags, a short touch clicks, a long press right-clicks, two fingers scroll.
  final Map<int, Offset> _touches = {};
  Offset? _down;
  bool _dragging = false, _scrolling = false, _longPressed = false;
  Timer? _hold;

  PcConnection get _c => widget.connection;

  @override
  void initState() {
    super.initState();
    SystemChrome.setEnabledSystemUIMode(SystemUiMode.immersiveSticky);
    _c.onVideoSize = (w, h) => unawaited(_start(w, h));
    _c.onVideo = (f) => unawaited(_show(f));
    _c.onLatency = (ms) {
      if (mounted) setState(() => _latency = ms);
    };
    _c.closed.then((_) {
      if (mounted) Navigator.of(context).maybePop();
    });
    // The size may have arrived before this screen existed; a key frame restarts cleanly.
    _c.requestKeyFrame();
  }

  Future<void> _start(int w, int h) async {
    final run = ++_starting;
    try {
      final id = await _video.invokeMethod<int>('start', {'width': w, 'height': h});
      if (!mounted || run != _starting) return;
      setState(() {
        _texture = id;
        _size = Size(w.toDouble(), h.toDouble());
      });
      _c.requestKeyFrame();
    } on PlatformException {
      _c.close();
    }
  }

  Future<void> _show(VideoFrame f) async {
    final reply = await _frames.send(ByteData.sublistView(f.packet));
    _c.acknowledge(f.sequence);
    final ok = reply != null && reply.lengthInBytes == 1 && reply.getUint8(0) == 1;
    if (ok) {
      _keyRequested = false;
    } else if (!_keyRequested) {
      _keyRequested = true;
      _c.requestKeyFrame();
    }
  }

  Map<String, Object?> _at(Offset p, Size area) => {
        'x': (p.dx / area.width).clamp(0.0, 1.0),
        'y': (p.dy / area.height).clamp(0.0, 1.0),
      };

  void _onDown(PointerDownEvent e, Size area) {
    _touches[e.pointer] = e.localPosition;
    if (_touches.length == 1) {
      _down = e.localPosition;
      _dragging = _scrolling = _longPressed = false;
      _c.sendInput({'k': 'move', ..._at(e.localPosition, area)});
      _hold = Timer(const Duration(milliseconds: 550), () {
        _longPressed = true;
        HapticFeedback.mediumImpact();
        _c.sendInput({'k': 'down', 'b': 1});
        _c.sendInput({'k': 'up', 'b': 1});
      });
    } else {
      _hold?.cancel();
      if (_dragging) _c.sendInput({'k': 'up', 'b': 0});
      _dragging = false;
      _scrolling = true;
    }
  }

  void _onMove(PointerMoveEvent e, Size area) {
    _touches[e.pointer] = e.localPosition;
    if (_scrolling) {
      if (e.pointer == _touches.keys.first) {
        final dy = (e.delta.dy * 3).round().clamp(-2400, 2400);
        final dx = (-e.delta.dx * 3).round().clamp(-2400, 2400);
        if (dx != 0 || dy != 0) _c.sendInput({'k': 'wheel', 'dx': dx, 'dy': dy});
      }
      return;
    }
    final start = _down;
    if (start == null || _longPressed) return;
    if (!_dragging && (e.localPosition - start).distance > 10) {
      _hold?.cancel();
      _dragging = true;
      _c.sendInput({'k': 'down', 'b': 0, ..._at(start, area)});
    }
    if (_dragging) _c.sendInput({'k': 'move', ..._at(e.localPosition, area)});
  }

  void _onUp(PointerEvent e, Size area, {bool cancelled = false}) {
    _touches.remove(e.pointer);
    if (_touches.isNotEmpty) return;
    _hold?.cancel();
    if (_dragging) {
      _c.sendInput({'k': 'up', 'b': 0, ..._at(e.localPosition, area)});
    } else if (!_scrolling && !_longPressed && !cancelled) {
      _c.sendInput({'k': 'down', 'b': 0, ..._at(e.localPosition, area)});
      _c.sendInput({'k': 'up', 'b': 0});
    }
    _dragging = _scrolling = false;
    _down = null;
  }

  @override
  void dispose() {
    _hold?.cancel();
    _c.onVideo = null;
    _c.onVideoSize = null;
    _c.onLatency = null;
    _c.close();
    _video.invokeMethod<void>('stop');
    SystemChrome.setEnabledSystemUIMode(SystemUiMode.edgeToEdge);
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final texture = _texture;
    return Scaffold(
      backgroundColor: Colors.black,
      body: Stack(children: [
        Center(
          child: AspectRatio(
            aspectRatio: _size.width / _size.height,
            child: texture == null
                ? const Center(child: CircularProgressIndicator())
                : LayoutBuilder(builder: (context, box) {
                    final area = box.biggest;
                    return Listener(
                      key: const Key('display'),
                      behavior: HitTestBehavior.opaque,
                      onPointerDown: (e) => _onDown(e, area),
                      onPointerMove: (e) => _onMove(e, area),
                      onPointerUp: (e) => _onUp(e, area),
                      onPointerCancel: (e) => _onUp(e, area, cancelled: true),
                      child: Texture(textureId: texture),
                    );
                  }),
          ),
        ),
        SafeArea(
          child: Align(
            alignment: Alignment.topRight,
            child: Padding(
              padding: const EdgeInsets.all(8),
              child: Material(
                color: const Color(0xCC1C1C22),
                borderRadius: BorderRadius.circular(24),
                child: Row(mainAxisSize: MainAxisSize.min, children: [
                  if (_bar) ...[
                    const SizedBox(width: 16),
                    Text(_latency == null ? '— ms' : '$_latency ms',
                        key: const Key('latency'),
                        style: const TextStyle(color: Colors.white, fontSize: 13)),
                    IconButton(
                      key: const Key('disconnect'),
                      tooltip: '연결 종료',
                      color: Colors.white,
                      icon: const Icon(Icons.close),
                      onPressed: _c.close,
                    ),
                  ],
                  IconButton(
                    tooltip: _bar ? '메뉴 접기' : '메뉴 펼치기',
                    color: Colors.white,
                    icon: Icon(_bar ? Icons.chevron_right : Icons.chevron_left),
                    onPressed: () => setState(() => _bar = !_bar),
                  ),
                ]),
              ),
            ),
          ),
        ),
      ]),
    );
  }
}
