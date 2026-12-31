import 'dart:async';

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../app_settings.dart';
import '../design/theme.dart';
import '../design/two_screens.dart';
import '../net/pc_connection.dart';
import '../net/pc_store.dart';
import '../services/subscription_service.dart';
import '../strings.dart';
import 'subscription_screen.dart';

/// One entry per size, at its highest rate, so no size the PC offers is missing from the list.
List<({int w, int h, int fps})> displaySizes(List<({int w, int h, int fps})> modes) {
  final best = <(int, int), ({int w, int h, int fps})>{};
  for (final m in modes) {
    final known = best[(m.w, m.h)];
    if (known == null || m.fps > known.fps) best[(m.w, m.h)] = m;
  }
  return best.values.toList();
}

/// Shows the PC display full screen and sends touches and keys back when the PC allows it.
class DisplayScreen extends StatefulWidget {
  const DisplayScreen({
    super.key,
    required this.connection,
    required this.pc,
    required this.store,
    required this.settings,
    this.subs,
    this.reconnect,
    this.picture,
  });
  final PcConnection connection;
  final SavedPc pc;
  final PcStore store;
  final AppSettings settings;
  final SubscriptionService? subs;

  /// Replaceable for tests; by default connects again with the saved approval.
  final Future<PcConnection> Function()? reconnect;

  /// Stands in for the video in rendered previews, where no hardware decoder exists.
  final Widget? picture;

  @override
  State<DisplayScreen> createState() => DisplayScreenState();
}

class DisplayScreenState extends State<DisplayScreen> {
  static const _video = MethodChannel('sol/video');
  static const _frames = BasicMessageChannel<ByteData?>('sol/frames', BinaryCodec());
  static const _retryDelays = [0, 1, 2, 4, 8, 8, 8];

  late PcConnection _c = widget.connection;
  int? _texture;
  Size _size = const Size(1920, 1080);
  List<({int w, int h, int fps})> _modes = const [];
  int? _latency, _fps;
  int _starting = 0, _shown = 0;
  bool _keyRequested = false, _leaving = false, _lost = false;
  bool _menu = true, _typing = false;
  Timer? _count, _hideMenu;

  AppSettings get _settings => widget.settings;
  bool get _isPremium => widget.subs == null ? true : widget.subs!.isPremium;

  void _openUpgrade() {
    final subs = widget.subs;
    if (subs == null) return;
    Navigator.of(context).push(
      MaterialPageRoute<void>(builder: (_) => SubscriptionScreen(settings: _settings, subs: subs)),
    );
  }

  @override
  void initState() {
    super.initState();
    SystemChrome.setEnabledSystemUIMode(SystemUiMode.immersiveSticky);
    _attach();
    _scheduleHide(const Duration(seconds: 5));
    _count = Timer.periodic(const Duration(seconds: 1), (_) {
      if (!mounted || (_shown == 0 && _fps == 0)) return;
      setState(() => _fps = _shown);
      _shown = 0;
    });
  }

  void _attach() {
    final c = _c;
    c.onVideoSize = (w, h) => unawaited(_start(w, h));
    c.onDisplayModes = (modes) {
      if (mounted) setState(() => _modes = modes);
    };
    c.onVideo = (f) => unawaited(_show(c, f));
    c.onLatency = (ms) {
      if (mounted) setState(() => _latency = ms);
    };
    c.closed.then((_) => unawaited(_reconnect(c)));
    c.setTier(_isPremium);
    final bitrate = _isPremium ? _settings.quality.bitrate : Quality.smooth.bitrate;
    c.setBitrate(bitrate);
    c.setFps(_isPremium ? 60 : 30);
    // The size may have arrived before this screen existed; a key frame restarts cleanly.
    c.requestKeyFrame();
  }

  Future<void> _reconnect(PcConnection dead) async {
    if (_leaving || !mounted || dead != _c) return;
    setState(() {
      _lost = true;
      _typing = false;
    });
    var code = 'closed';
    for (final wait in _retryDelays) {
      await Future<void>.delayed(Duration(seconds: wait));
      if (_leaving || !mounted) return;
      try {
        final next = widget.reconnect != null
            ? await widget.reconnect!()
            : await PcConnection.connect(widget.pc, await widget.store.deviceId());
        if (_leaving || !mounted) return next.close();
        setState(() {
          _c = next;
          _lost = false;
        });
        return _attach();
      } on ConnectionFailure catch (e) {
        code = e.code;
        // Trust problems never fix themselves; retrying would only trigger the PC's lockout.
        if (const {'unauthorized', 'identity_changed', 'app_outdated', 'pc_outdated'}.contains(code)) break;
      }
    }
    if (_leaving || !mounted) return;
    final messenger = ScaffoldMessenger.of(context);
    _leave();
    messenger.showSnackBar(SnackBar(
        behavior: SnackBarBehavior.floating,
        duration: const Duration(seconds: 8),
        content: Text(_settings.strings.failure(code))));
  }

  void _leave() {
    if (_leaving) return;
    _leaving = true;
    Navigator.of(context).pop();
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
      if (mounted) _leave();
    }
  }

  Future<void> _show(PcConnection c, VideoFrame f) async {
    final reply = await _frames.send(ByteData.sublistView(f.packet));
    c.acknowledge(f.sequence);
    final ok = reply != null && reply.lengthInBytes == 1 && reply.getUint8(0) == 1;
    if (ok) {
      _keyRequested = false;
      _shown++;
    } else if (!_keyRequested) {
      _keyRequested = true;
      c.requestKeyFrame();
    }
  }

  void _scheduleHide([Duration after = const Duration(seconds: 4)]) {
    _hideMenu?.cancel();
    // A screen reader user must not have controls vanish.
    _hideMenu = Timer(after, () {
      if (mounted && !MediaQuery.accessibleNavigationOf(context)) setState(() => _menu = false);
    });
  }

  @override
  void dispose() {
    _leaving = true;
    _count?.cancel();
    _hideMenu?.cancel();
    _c
      ..onVideo = null
      ..onVideoSize = null
      ..onDisplayModes = null
      ..onLatency = null
      ..close();
    unawaited(_video.invokeMethod<void>('stop').catchError((Object _) {}));
    SystemChrome.setEnabledSystemUIMode(SystemUiMode.edgeToEdge);
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => ListenableBuilder(listenable: _settings, builder: _content);

  Widget _content(BuildContext context, Widget? _) {
    final s = _settings.strings;
    final picture = widget.picture ?? (_texture == null ? null : Texture(textureId: _texture!));
    return AnnotatedRegion<SystemUiOverlayStyle>(
      value: SystemUiOverlayStyle.light,
      child: Scaffold(
        backgroundColor: Colors.black,
        resizeToAvoidBottomInset: false,
        body: Stack(fit: StackFit.expand, children: [
          if (picture != null)
            FittedBox(
              fit: _settings.fill ? BoxFit.cover : BoxFit.contain,
              clipBehavior: Clip.hardEdge,
              child: SizedBox.fromSize(
                size: _size,
                child: PcPointer(
                  key: const Key('display'),
                  area: _size,
                  mode: _isPremium ? _settings.pointer : PointerMode.touch,
                  send: (e) => _c.sendInput(e),
                  child: picture,
                ),
              ),
            ),
          if (picture == null || _lost) _Waiting(text: s[_lost ? 'live.reconnect' : 'live.wait'], s: s, onEnd: _leave),
          if (_typing)
            Align(
              alignment: Alignment.bottomCenter,
              child: Padding(
                padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
                child: PcKeyboard(
                    hint: s['live.type'], send: (e) => _c.sendInput(e), onClose: () => setState(() => _typing = false)),
              ),
            ),
          if (!_lost && picture != null) _controls(s),
        ]),
      ),
    );
  }

  void _pickDisplayOptions() {
    final s = _settings.strings;
    showModalBottomSheet<void>(
      context: context,
      backgroundColor: Sol.lakeDeep,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
      builder: (ctx) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(20, 16, 20, 20),
          child: SingleChildScrollView(
            child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Text(s['live.resolution'],
                  style: Theme.of(ctx).textTheme.titleLarge!.copyWith(color: Sol.onLake)),
              const SizedBox(height: 12),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [
                  for (final m in displaySizes(_modes))
                    Builder(builder: (_) {
                      final maxDim = m.w >= m.h ? m.w : m.h;
                      final minDim = m.w >= m.h ? m.h : m.w;
                      final isProMode = maxDim > 1280 || minDim > 720;
                      return ChoiceChip(
                        label: Text('${m.w}×${m.h}${isProMode && !_isPremium ? ' · PRO' : ''}'),
                        selected: m.w == _size.width.round() && m.h == _size.height.round(),
                        onSelected: (_) {
                          if (!_isPremium && isProMode) {
                            Navigator.of(ctx).pop();
                            _openUpgrade();
                            return;
                          }
                          _c.setResolution(m.w, m.h, fps: _isPremium ? m.fps : 30);
                          Navigator.of(ctx).pop();
                        },
                      );
                    }),
                ],
              ),
              const SizedBox(height: 18),
              Text(s['set.quality'],
                  style: Theme.of(ctx).textTheme.titleMedium!.copyWith(color: Sol.onLake)),
              const SizedBox(height: 8),
              Wrap(
                spacing: 8,
                children: [
                  for (final q in Quality.values)
                    ChoiceChip(
                      label: Text('${s['quality.${q.name}']}${q != Quality.smooth && !_isPremium ? ' · PRO' : ''}'),
                      selected: (_isPremium ? _settings.quality : Quality.smooth) == q,
                      onSelected: (_) {
                        if (!_isPremium && q != Quality.smooth) {
                          Navigator.of(ctx).pop();
                          _openUpgrade();
                          return;
                        }
                        _settings.update((x) => x.quality = q);
                        _c.setBitrate(q.bitrate);
                        Navigator.of(ctx).pop();
                      },
                    ),
                ],
              ),
            ]),
          ),
        ),
      ),
    );
  }

  /// A slim handle on the edge; opening it never covers title bars or the taskbar.
  Widget _controls(Strings s) {
    final stats = [
      if (_latency != null) '$_latency ms',
      if ((_fps ?? 0) > 0) '$_fps fps',
    ].join('\n');
    Widget button(IconData icon, String label, VoidCallback onTap, {bool on = false, Key? key}) => IconButton(
          key: key,
          tooltip: label,
          isSelected: on,
          color: Sol.onLake,
          style: IconButton.styleFrom(
              minimumSize: const Size(48, 46), backgroundColor: on ? const Color(0x40FFB238) : null),
          icon: Icon(icon, size: 22, color: on ? Sol.sun : Sol.onLake),
          onPressed: () {
            HapticFeedback.selectionClick();
            _scheduleHide();
            onTap();
          },
        );
    final track = _settings.pointer == PointerMode.trackpad;
    return SafeArea(
      child: Align(
        alignment: AlignmentDirectional.centerEnd,
        child: AnimatedSwitcher(
          duration: const Duration(milliseconds: 180),
          transitionBuilder: (child, a) => FadeTransition(
              opacity: a,
              child: SlideTransition(
                  position: Tween(begin: const Offset(.3, 0), end: Offset.zero).animate(a), child: child)),
          child: !_menu || _typing
              ? Semantics(
                  key: const ValueKey('handle'),
                  button: true,
                  label: s['live.menu'],
                  child: GestureDetector(
                    behavior: HitTestBehavior.opaque,
                    onTap: () {
                      setState(() {
                        _menu = true;
                        _typing = false;
                      });
                      _scheduleHide();
                    },
                    child: SizedBox(
                      width: 28,
                      height: 96,
                      child: Center(
                        child: Container(
                          width: 5,
                          height: 52,
                          decoration: BoxDecoration(
                            color: const Color(0xCCF4FAFA),
                            borderRadius: BorderRadius.circular(3),
                            boxShadow: const [BoxShadow(color: Color(0x80000000), blurRadius: 4)],
                          ),
                        ),
                      ),
                    ),
                  ),
                )
              : Padding(
                  key: const ValueKey('menu'),
                  padding: const EdgeInsetsDirectional.only(end: 10),
                  child: Material(
                    color: const Color(0xF007262F),
                    borderRadius: BorderRadius.circular(20),
                    child: SingleChildScrollView(
                      padding: const EdgeInsets.all(5),
                      child: Column(mainAxisSize: MainAxisSize.min, children: [
                        if (_settings.showStats && stats.isNotEmpty)
                          Padding(
                            padding: const EdgeInsets.fromLTRB(2, 7, 2, 5),
                            child: Text(stats,
                                key: const Key('latency'),
                                textAlign: TextAlign.center,
                                style: const TextStyle(
                                    color: Sol.onLake,
                                    fontSize: 12,
                                    height: 1.4,
                                    fontWeight: FontWeight.w600,
                                    fontFeatures: [FontFeature.tabularFigures()])),
                          ),
                        if (_c.inputAllowed) ...[
                          button(track ? Icons.mouse_outlined : Icons.touch_app_outlined,
                              s[track ? 'live.trackpad' : 'live.touch'],
                              () {
                                if (!track && !_isPremium) return _openUpgrade();
                                _settings.update((x) => x.pointer = track ? PointerMode.touch : PointerMode.trackpad);
                              }),
                          button(Icons.keyboard_outlined, s['live.keyboard'], () {
                            if (!_isPremium) return _openUpgrade();
                            setState(() => _typing = true);
                          }, key: const Key('keyboard')),
                        ] else
                          button(Icons.touch_app_outlined, s['live.noinput'], () {
                            ScaffoldMessenger.of(context).showSnackBar(SnackBar(
                                behavior: SnackBarBehavior.floating, content: Text(s['live.noinput'])));
                          }),
                        button(_settings.fill ? Icons.fit_screen_outlined : Icons.fullscreen,
                            s[_settings.fill ? 'live.fit' : 'live.fill'],
                            () => _settings.update((x) => x.fill = !x.fill)),
                        if (_modes.isNotEmpty)
                          button(Icons.display_settings_outlined, s['live.resolution'], _pickDisplayOptions),
                        button(Icons.close, s['live.end'], _leave, key: const Key('disconnect')),
                      ]),
                    ),
                  ),
                ),
        ),
      ),
    );
  }
}

class _Waiting extends StatelessWidget {
  const _Waiting({required this.text, required this.s, required this.onEnd});
  final String text;
  final Strings s;
  final VoidCallback onEnd;
  @override
  Widget build(BuildContext context) => ColoredBox(
        color: const Color(0xF207262F),
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: Column(mainAxisSize: MainAxisSize.min, children: [
              const SizedBox(width: 260, child: TwoScreens(sun: .3, phone: .35)),
              const SizedBox(height: 28),
              Semantics(
                liveRegion: true,
                child: Text(text,
                    textAlign: TextAlign.center,
                    style: Theme.of(context).textTheme.titleLarge!.copyWith(color: Sol.onLake)),
              ),
              const SizedBox(height: 20),
              const SizedBox(
                  width: 120,
                  child: LinearProgressIndicator(
                      color: Sol.sun, backgroundColor: Sol.lakeLift, borderRadius: BorderRadius.all(Radius.circular(3)))),
              const SizedBox(height: 20),
              TextButton(
                  onPressed: onEnd,
                  style: TextButton.styleFrom(foregroundColor: Sol.onLake),
                  child: Text(s['live.end'])),
            ]),
          ),
        ),
      );
}

/// Turns fingers into PC pointer events.
///
/// Direct touch: tap = click, hold = right-click, drag = drag, two fingers = scroll.
/// Trackpad: one finger moves the pointer; tap then drag holds the button.
class PcPointer extends StatefulWidget {
  const PcPointer({super.key, required this.area, required this.mode, required this.send, required this.child});
  final Size area;
  final PointerMode mode;
  final void Function(Map<String, Object?> event) send;
  final Widget child;
  @override
  State<PcPointer> createState() => _PcPointerState();
}

class _PcPointerState extends State<PcPointer> {
  final Map<int, Offset> _touches = {};
  Offset? _down, _downLocal;
  bool _moved = false, _holding = false, _scrolling = false, _longPressed = false;
  double _restX = 0, _restY = 0;
  Timer? _hold;
  DateTime _lastTap = DateTime(0);

  bool get _track => widget.mode == PointerMode.trackpad;

  Map<String, Object?> _at(Offset p) => _track
      ? const {}
      : {'x': (p.dx / widget.area.width).clamp(0.0, 1.0), 'y': (p.dy / widget.area.height).clamp(0.0, 1.0)};

  void _button(bool down, int b, [Offset? at]) =>
      widget.send({'k': down ? 'down' : 'up', 'b': b, if (at != null) ..._at(at)});

  void _onDown(PointerDownEvent e) {
    _touches[e.pointer] = e.position;
    if (_touches.length > 1) {
      _hold?.cancel();
      if (_holding) _button(false, 0);
      _holding = false;
      _scrolling = !_longPressed;
      return;
    }
    _down = e.position;
    _downLocal = e.localPosition;
    _moved = _scrolling = _longPressed = false;
    _restX = _restY = 0;
    if (_track) {
      if (DateTime.now().difference(_lastTap).inMilliseconds < 280) {
        _holding = true;
        _button(true, 0);
        return;
      }
    } else {
      widget.send({'k': 'move', ..._at(e.localPosition)});
    }
    _hold = Timer(const Duration(milliseconds: 550), () {
      _longPressed = true;
      HapticFeedback.mediumImpact();
      _button(true, 1);
      _button(false, 1);
    });
  }

  /// Rounds movement without losing the fraction, so slow motion stays precise.
  void _relative(String kind, double dx, double dy) {
    _restX += dx;
    _restY += dy;
    final x = _restX.truncate().clamp(-2400, 2400), y = _restY.truncate().clamp(-2400, 2400);
    if (x == 0 && y == 0) return;
    _restX -= x;
    _restY -= y;
    widget.send({'k': kind, 'dx': x, 'dy': y});
  }

  void _onMove(PointerMoveEvent e) {
    final before = _touches[e.pointer];
    if (before == null) return;
    _touches[e.pointer] = e.position;
    final delta = e.position - before;
    if (_scrolling) {
      if (e.pointer == _touches.keys.first) _relative('wheel', -delta.dx * 3, delta.dy * 3);
      return;
    }
    if (_longPressed) return;
    if (!_moved && (e.position - _down!).distance > 10) {
      _hold?.cancel();
      _moved = true;
      if (!_track) {
        _holding = true;
        _button(true, 0, _downLocal);
      }
    }
    if (!_moved) return;
    if (_track) {
      _relative('rel', delta.dx * 1.6, delta.dy * 1.6);
    } else {
      widget.send({'k': 'move', ..._at(e.localPosition)});
    }
  }

  void _onUp(PointerEvent e, {bool cancelled = false}) {
    if (_touches.remove(e.pointer) == null || _touches.isNotEmpty) return;
    _hold?.cancel();
    if (_holding) {
      _button(false, 0, e.localPosition);
    } else if (!_moved && !_scrolling && !_longPressed && !cancelled) {
      _button(true, 0, e.localPosition);
      _button(false, 0);
      _lastTap = DateTime.now();
    }
    _holding = _scrolling = false;
  }

  @override
  void dispose() {
    _hold?.cancel();
    if (_holding) _button(false, 0);
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Listener(
        behavior: HitTestBehavior.opaque,
        onPointerDown: _onDown,
        onPointerMove: _onMove,
        onPointerUp: _onUp,
        onPointerCancel: (e) => _onUp(e, cancelled: true),
        child: widget.child,
      );
}

/// Types on the PC. Text is sent once the phone's keyboard has finished composing it,
/// so Korean, Japanese and Chinese input arrives whole.
class PcKeyboard extends StatefulWidget {
  const PcKeyboard({super.key, required this.hint, required this.send, required this.onClose});
  final String hint;
  final void Function(Map<String, Object?> event) send;
  final VoidCallback onClose;
  @override
  State<PcKeyboard> createState() => _PcKeyboardState();
}

class _PcKeyboardState extends State<PcKeyboard> {
  // An invisible first character makes backspace on an "empty" field visible to us.
  static const _anchor = '\u200b';
  final _text = TextEditingController(text: _anchor);
  final _focus = FocusNode();
  final _held = <int>{};

  static const _modifiers = {'Ctrl': 0xA2, 'Alt': 0xA4, 'Shift': 0xA0, 'Win': 0x5B};
  static const _keys = {
    'Esc': 0x1B, 'Tab': 0x09, 'Del': 0x2E, 'Home': 0x24, 'End': 0x23, '←': 0x25, '↑': 0x26, '↓': 0x28, '→': 0x27, //
    'C': 0x43, 'V': 0x56, 'X': 0x58, 'Z': 0x5A, 'A': 0x41, 'S': 0x53, 'F4': 0x73, 'F5': 0x74, 'F11': 0x7A,
  };

  @override
  void initState() {
    super.initState();
    _text.addListener(_changed);
  }

  void _changed() {
    final v = _text.value;
    if (v.composing.isValid && !v.composing.isCollapsed) return;
    if (v.text == _anchor) return;
    if (!v.text.contains(_anchor)) _press(0x08);
    final typed = v.text.replaceAll(_anchor, '');
    for (var i = 0; i < typed.length; i += 500) {
      widget.send({'k': 'text', 's': typed.substring(i, i + 500 > typed.length ? typed.length : i + 500)});
    }
    _text.value = const TextEditingValue(text: _anchor, selection: TextSelection.collapsed(offset: 1));
  }

  void _press(int vk) {
    widget.send({'k': 'key', 'vk': vk, 'd': true});
    widget.send({'k': 'key', 'vk': vk, 'd': false});
    _release();
  }

  void _toggle(int vk) {
    setState(() => _held.contains(vk) ? _held.remove(vk) : _held.add(vk));
    widget.send({'k': 'key', 'vk': vk, 'd': _held.contains(vk)});
  }

  void _release() {
    if (_held.isEmpty) return;
    for (final vk in _held) {
      widget.send({'k': 'key', 'vk': vk, 'd': false});
    }
    _held.clear();
    if (mounted) setState(() {});
  }

  @override
  void deactivate() {
    for (final vk in _held) {
      widget.send({'k': 'key', 'vk': vk, 'd': false});
    }
    _held.clear();
    super.deactivate();
  }

  @override
  void dispose() {
    _text.dispose();
    _focus.dispose();
    super.dispose();
  }

  Widget _key(String label, VoidCallback onTap, {bool on = false}) => Padding(
        padding: const EdgeInsets.symmetric(horizontal: 3),
        child: Material(
          color: on ? Sol.sun : Sol.lakeLift,
          borderRadius: BorderRadius.circular(10),
          child: InkWell(
            borderRadius: BorderRadius.circular(10),
            onTap: () {
              HapticFeedback.selectionClick();
              onTap();
            },
            child: Container(
              constraints: const BoxConstraints(minWidth: 46, minHeight: 44),
              padding: const EdgeInsets.symmetric(horizontal: 12),
              alignment: Alignment.center,
              child: Text(label,
                  style: TextStyle(
                      color: on ? Sol.onSun : Sol.onLake, fontSize: 15, fontWeight: FontWeight.w600)),
            ),
          ),
        ),
      );

  @override
  Widget build(BuildContext context) => Material(
        color: const Color(0xF507262F),
        child: SafeArea(
          top: false,
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            SizedBox(
              height: 60,
              child: ListView(
                scrollDirection: Axis.horizontal,
                padding: const EdgeInsets.fromLTRB(9, 8, 9, 8),
                children: [
                  for (final m in _modifiers.entries) _key(m.key, () => _toggle(m.value), on: _held.contains(m.value)),
                  for (final k in _keys.entries) _key(k.key, () => _press(k.value)),
                ],
              ),
            ),
            Padding(
              padding: const EdgeInsetsDirectional.fromSTEB(12, 0, 4, 8),
              child: Row(children: [
                Expanded(
                  child: TextField(
                    controller: _text,
                    focusNode: _focus,
                    autofocus: true,
                    autocorrect: false,
                    enableSuggestions: false,
                    cursorColor: Sol.sun,
                    style: const TextStyle(color: Sol.onLake, fontSize: 16),
                    textInputAction: TextInputAction.send,
                    onEditingComplete: () {},
                    onSubmitted: (_) {
                      _text.value = _text.value.copyWith(composing: TextRange.empty);
                      _press(0x0D);
                    },
                    decoration: InputDecoration(
                      isDense: true,
                      labelText: widget.hint,
                      floatingLabelBehavior: FloatingLabelBehavior.never,
                      labelStyle: const TextStyle(color: Sol.onLakeQuiet),
                      fillColor: Sol.lake,
                      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
                    ),
                  ),
                ),
                IconButton(
                    color: Sol.onLake, icon: const Icon(Icons.keyboard_hide_outlined), onPressed: widget.onClose),
              ]),
            ),
          ]),
        ),
      );
}
