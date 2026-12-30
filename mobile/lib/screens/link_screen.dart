import 'dart:io';

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../app_settings.dart';
import '../design/parts.dart';
import '../design/theme.dart';
import '../design/two_screens.dart';
import '../net/pc_connection.dart';
import '../net/pc_store.dart';
import '../services/subscription_service.dart';
import 'display_screen.dart';
import 'qr_scan_screen.dart';

typedef Link = Future<(PcConnection, SavedPc)> Function(void Function(String code) onCode);

/// Connecting, comparing the pairing number, and explaining a failure.
class LinkScreen extends StatefulWidget {
  const LinkScreen({
    super.key,
    required this.settings,
    required this.name,
    required this.link,
    required this.store,
    this.subs,
  });

  LinkScreen.saved({
    Key? key,
    required AppSettings settings,
    required PcStore store,
    required SavedPc pc,
    SubscriptionService? subs,
  }) : this(
          key: key,
          settings: settings,
          store: store,
          subs: subs,
          name: pc.name,
          link: (_) async => (await PcConnection.connect(pc, await store.deviceId()), pc),
        );

  LinkScreen.pair({
    Key? key,
    required AppSettings settings,
    required PcStore store,
    required String name,
    required String host,
    required int port,
    SubscriptionService? subs,
  }) : this(
          key: key,
          settings: settings,
          store: store,
          subs: subs,
          name: name,
          link: (onCode) async => PcConnection.pairWithCode(
            host: host,
            port: port,
            deviceId: await store.deviceId(),
            deviceName: await deviceName(),
            onCode: onCode,
          ),
        );

  LinkScreen.pairQr({
    Key? key,
    required AppSettings settings,
    required PcStore store,
    required QrPairingPayload payload,
    SubscriptionService? subs,
  }) : this(
          key: key,
          settings: settings,
          store: store,
          subs: subs,
          name: payload.host,
          link: (_) async => PcConnection.pairWithQr(
            host: payload.host,
            port: payload.port,
            fingerprint: payload.fingerprint,
            secret: payload.secret,
            deviceId: await store.deviceId(),
            deviceName: await deviceName(),
          ),
        );

  final AppSettings settings;
  final PcStore store;
  final SubscriptionService? subs;
  final String name;
  final Link link;

  /// The phone's own model name, so the PC user recognises which device is asking.
  static Future<String> deviceName() async {
    try {
      final n = await const MethodChannel('sol/video').invokeMethod<String>('deviceName');
      if (n != null && n.trim().isNotEmpty) return n.trim();
    } on PlatformException {
      // Falls through to the generic name.
    } on MissingPluginException {
      // Same: only the label on the PC is affected.
    }
    return Platform.isIOS ? 'iPhone / iPad' : 'Android';
  }

  @override
  State<LinkScreen> createState() => _LinkScreenState();
}

class _LinkScreenState extends State<LinkScreen> with SingleTickerProviderStateMixin {
  late final _travel = AnimationController(vsync: this, duration: const Duration(milliseconds: 2400));
  String? _code, _error;

  @override
  void initState() {
    super.initState();
    _run();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (MediaQuery.disableAnimationsOf(context)) {
      _travel.stop();
      _travel.value = .5;
    } else if (_error == null && !_travel.isAnimating) {
      _travel.repeat(reverse: true);
    }
  }

  @override
  void dispose() {
    _travel.dispose();
    super.dispose();
  }

  Future<void> _run() async {
    try {
      final (c, pc) = await widget.link((code) {
        if (!mounted) return;
        HapticFeedback.mediumImpact();
        setState(() => _code = code);
      });
      // Left while connecting: never keep an unseen connection open.
      if (!mounted) return c.close();
      await widget.store.save(pc);
      if (!mounted) return c.close();
      HapticFeedback.lightImpact();
      await Navigator.of(context).pushReplacement(PageRouteBuilder<void>(
        transitionDuration: const Duration(milliseconds: 350),
        pageBuilder: (_, _, _) => DisplayScreen(
            connection: c, pc: pc, store: widget.store, settings: widget.settings, subs: widget.subs),
        transitionsBuilder: (_, a, _, child) => FadeTransition(opacity: a, child: child),
      ));
    } on ConnectionFailure catch (e) {
      _fail(e.code);
    } catch (_) {
      _fail('closed');
    }
  }

  void _fail(String code) {
    if (!mounted) return;
    HapticFeedback.heavyImpact();
    _travel.stop();
    setState(() {
      _error = code;
      _code = null;
    });
  }

  void _retry() {
    setState(() => _error = null);
    if (!MediaQuery.disableAnimationsOf(context)) _travel.repeat(reverse: true);
    _run();
  }

  @override
  Widget build(BuildContext context) {
    final s = widget.settings.strings;
    final t = Theme.of(context).textTheme;
    final failed = _error != null;
    final title = failed
        ? s['link.failed']
        : _code != null
            ? s['link.code']
            : s['link.connecting'].replaceFirst('{name}', widget.name);
    final body = failed ? s.failure(_error!) : s[_code != null ? 'link.code.body' : 'link.secure'];

    final picture = AnimatedBuilder(
      animation: _travel,
      builder: (_, _) {
        final v = Curves.easeInOut.transform(_travel.value);
        return TwoScreens(sun: failed ? 0 : v, phone: failed ? 0 : .25 + .75 * v);
      },
    );
    final words = Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Semantics(
        liveRegion: true,
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(title, key: failed ? const Key('error') : null, style: t.headlineSmall!.copyWith(color: Sol.onLake)),
          const SizedBox(height: 8),
          Text(body, style: t.bodyLarge!.copyWith(color: Sol.onLakeQuiet)),
        ]),
      ),
      if (_code != null) ...[const SizedBox(height: 24), CodeTiles(_code!)],
      const SizedBox(height: 28),
      if (failed) FilledButton(key: const Key('retry'), onPressed: _retry, child: Text(s['link.retry'])),
      TextButton(
        onPressed: () => Navigator.of(context).pop(),
        style: TextButton.styleFrom(foregroundColor: Sol.onLake, minimumSize: const Size(48, 52)),
        child: Text(s[failed ? 'link.back' : 'cancel']),
      ),
    ]);
    return Scaffold(
      backgroundColor: Sol.lake,
      body: LakeStage(
        child: SafeArea(
          child: LayoutBuilder(builder: (context, box) {
            final wide = box.maxWidth > box.maxHeight && box.maxWidth > 640;
            return Padding(
              padding: EdgeInsets.fromLTRB(wide ? 48 : 0, 24, wide ? 48 : 0, 16),
              child: wide
                  ? Row(children: [
                      Expanded(flex: 6, child: picture),
                      const SizedBox(width: 48),
                      Expanded(flex: 5, child: Center(child: SingleChildScrollView(child: words))),
                    ])
                  : Center(
                      child: ConstrainedBox(
                        constraints: const BoxConstraints(maxWidth: 560),
                        child: Column(children: [
                          Expanded(child: Center(child: TwoScreensBleed(child: picture))),
                          Padding(padding: const EdgeInsets.symmetric(horizontal: 24), child: words),
                        ]),
                      ),
                    ),
            );
          }),
        ),
      ),
    );
  }
}

/// Six large digits, grouped in threes so two people can read them out.
class CodeTiles extends StatelessWidget {
  const CodeTiles(this.code, {super.key});
  final String code;
  @override
  Widget build(BuildContext context) => Semantics(
        label: code.split('').join(' '),
        excludeSemantics: true,
        child: FittedBox(
          child: Directionality(
            textDirection: TextDirection.ltr,
            child: Row(key: const Key('code'), children: [
              for (var i = 0; i < code.length; i++) ...[
                if (i == 3) const SizedBox(width: 18) else if (i > 0) const SizedBox(width: 8),
                Container(
                  width: 50,
                  height: 66,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(color: Sol.onLake, borderRadius: BorderRadius.circular(14)),
                  child: Text(code[i],
                      style: const TextStyle(
                          fontSize: 38, fontWeight: FontWeight.w700, color: Sol.lakeDeep, height: 1)),
                ),
              ],
            ]),
          ),
        ),
      );
}
