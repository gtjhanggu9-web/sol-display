import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:url_launcher/url_launcher.dart';

import 'app_settings.dart';
import 'design/theme.dart';
import 'net/pc_store.dart';
import 'screens/home_screen.dart';
import 'screens/welcome_screen.dart';
import 'services/ad_service.dart';
import 'services/firebase_service.dart';
import 'services/subscription_service.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final settings = AppSettings();
  await settings.load();
  final firebase = FirebaseService();
  final subs = SubscriptionService(firebase: firebase);
  final ads = AdService(subs);
  await firebase.init();
  await subs.init();
  unawaited(ads.init());
  runApp(SolDisplayApp(
    settings: settings,
    store: PcStore(),
    firebase: firebase,
    subs: subs,
    ads: ads,
  ));
}

class SolDisplayApp extends StatefulWidget {
  const SolDisplayApp({
    super.key,
    required this.settings,
    required this.store,
    this.firebase,
    this.subs,
    this.ads,
  });
  final AppSettings settings;
  final PcStore store;
  final FirebaseService? firebase;
  final SubscriptionService? subs;
  final AdService? ads;

  @override
  State<SolDisplayApp> createState() => _SolDisplayAppState();
}

class _SolDisplayAppState extends State<SolDisplayApp> with WidgetsBindingObserver {
  UpdateStatus? _forceUpdate;
  bool _background = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _checkUpdate();
  }

  Future<void> _checkUpdate() async {
    final fb = widget.firebase;
    if (fb == null) return;
    final status = await fb.checkForceUpdate();
    if (mounted && status.forceRequired) {
      setState(() => _forceUpdate = status);
    }
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.paused) _background = true;
    if (state == AppLifecycleState.resumed) {
      // A permission question or the notification shade also ends in resumed: no ad over the QR scanner then.
      if (_background) widget.ads?.showAppOpenIfAvailable();
      _background = false;
      unawaited(widget.subs?.refreshSubscription());
    }
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    widget.ads?.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => ListenableBuilder(
        listenable: widget.settings,
        builder: (context, _) {
          final strings = widget.settings.strings;
          final dir = strings.isRtl ? TextDirection.rtl : TextDirection.ltr;
          return MaterialApp(
            title: 'Sol Display',
            debugShowCheckedModeBanner: false,
            theme: Sol.theme(Brightness.light),
            darkTheme: Sol.theme(Brightness.dark),
            themeMode: switch (widget.settings.theme) {
              ThemeChoice.system => ThemeMode.system,
              ThemeChoice.light => ThemeMode.light,
              ThemeChoice.dark => ThemeMode.dark,
            },
            builder: (context, child) => Directionality(
              textDirection: dir,
              child: Stack(children: [
                ?child,
                if (_forceUpdate != null) _ForceUpdateOverlay(strings: strings, status: _forceUpdate!),
              ]),
            ),
            home: AnimatedSwitcher(
              duration: const Duration(milliseconds: 350),
              child: widget.settings.welcomed
                  ? HomeScreen(
                      settings: widget.settings,
                      store: widget.store,
                      subs: widget.subs,
                      firebase: widget.firebase,
                      ads: widget.ads,
                    )
                  : WelcomeScreen(settings: widget.settings),
            ),
          );
        },
      );
}

class _ForceUpdateOverlay extends StatelessWidget {
  const _ForceUpdateOverlay({required this.strings, required this.status});
  final dynamic strings;
  final UpdateStatus status;

  @override
  Widget build(BuildContext context) {
    final c = Theme.of(context).colorScheme;
    final t = Theme.of(context).textTheme;
    return ColoredBox(
      color: const Color(0xCC07262F),
      child: Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 420),
            child: Material(
              color: c.surface,
              borderRadius: BorderRadius.circular(24),
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Text(strings['update.title'] as String, style: t.headlineSmall),
                  const SizedBox(height: 10),
                  Text(
                    (strings['update.body'] as String).replaceFirst('{ver}', status.latestVersion),
                    style: t.bodyLarge!.copyWith(color: c.onSurfaceVariant),
                  ),
                  const SizedBox(height: 20),
                  FilledButton(
                    onPressed: () => launchUrl(Uri.parse(status.storeUrl), mode: LaunchMode.externalApplication),
                    child: Text(strings['update.cta'] as String),
                  ),
                ]),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
