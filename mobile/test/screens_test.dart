import 'dart:async';
import 'dart:io';
import 'dart:ui' as ui;

import 'package:flutter/rendering.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sol_display/app_settings.dart';
import 'package:sol_display/design/theme.dart';
import 'package:sol_display/net/discovery.dart';
import 'package:sol_display/net/pc_connection.dart';
import 'package:sol_display/net/pc_store.dart';
import 'package:sol_display/screens/add_pc_screen.dart';
import 'package:sol_display/screens/display_screen.dart';
import 'package:sol_display/screens/home_screen.dart';
import 'package:sol_display/screens/link_screen.dart';
import 'package:sol_display/screens/qr_scan_screen.dart';
import 'package:sol_display/screens/settings_screen.dart';
import 'package:sol_display/screens/subscription_screen.dart';
import 'package:sol_display/screens/welcome_screen.dart';
import 'package:sol_display/services/ad_service.dart';
import 'package:sol_display/services/firebase_service.dart';
import 'package:sol_display/services/subscription_service.dart';
import 'package:sol_display/strings.dart';

/// Checks behaviour and overflow on every size, and writes the real screens to SOL_SHOTS when it is set.
class MemoryStore extends PcStore {
  MemoryStore([this.pcs = const []]);
  List<SavedPc> pcs;
  @override
  Future<List<SavedPc>> load() async => [...pcs];
  @override
  Future<String> deviceId() async => 'test';
  @override
  Future<void> save(SavedPc pc) async => pcs = [pc, ...pcs.where((p) => p.fingerprint != pc.fingerprint)];
  @override
  Future<void> remove(SavedPc pc) async => pcs = [...pcs.where((p) => p.fingerprint != pc.fingerprint)];
}

class TestSettings extends AppSettings {
  @override
  Future<void> update(void Function(AppSettings s) change) async {
    change(this);
    notifyListeners();
  }
}

class FakeConnection implements PcConnection {
  final sent = <Map<String, Object?>>[];
  final _closed = Completer<void>();
  @override
  void Function(VideoFrame)? onVideo;
  @override
  void Function(int, int)? onVideoSize;
  @override
  void Function(List<({int w, int h, int fps})>)? onDisplayModes;
  @override
  void Function(int)? onLatency;
  @override
  bool inputAllowed = true;
  @override
  Future<void> get closed => _closed.future;
  @override
  void sendInput(Map<String, Object?> event) => sent.add(event);
  @override
  void close() {
    if (!_closed.isCompleted) _closed.complete();
  }

  @override
  dynamic noSuchMethod(Invocation i) => null;
}

SavedPc pc(String name, int n) =>
    SavedPc(name: name, host: '192.0.2.$n', port: 47820, fingerprint: '$n', token: 'x');

const sizes = {
  'phone': Size(412, 846),
  'small': Size(320, 568),
  'land': Size(846, 412),
  'tablet': Size(1180, 820),
};

void main() {
  final out = Platform.environment['SOL_SHOTS'];
  final root = GlobalKey();

  final desktops = <String, ui.Image>{};
  setUpAll(() async {
    final sample = Platform.environment['SOL_DESKTOP'];
    if (sample != null) {
      for (final lang in ['ko', 'en']) {
        final codec = await ui.instantiateImageCodec(File('$sample/desktop-$lang.png').readAsBytesSync());
        desktops[lang] = (await codec.getNextFrame()).image;
      }
    }
    Future<void> font(String family, List<String> files) async {
      final l = FontLoader(family);
      for (final f in files) {
        if (File(f).existsSync()) l.addFont(File(f).readAsBytes().then(ByteData.sublistView));
      }
      await l.load();
    }

    const w = String.fromEnvironment('SOL_FONTS', defaultValue: r'C:\Windows\Fonts');
    for (final family in ['Roboto', 'packages/material_ui/Roboto']) {
      await font(family, ['$w\\malgun.ttf', '$w\\malgunbd.ttf']);
    }
    final icons = '${File(Platform.resolvedExecutable).parent.path}/../../../bin/cache/artifacts/material_fonts/MaterialIcons-Regular.otf';
    final flutter = Platform.environment['FLUTTER_ROOT'];
    for (final f in [icons, '$flutter/bin/cache/artifacts/material_fonts/MaterialIcons-Regular.otf']) {
      await font('MaterialIcons', [f]);
    }
    for (final name in ['sol/video', 'plugins.it_nomads.com/flutter_secure_storage']) {
      TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger
          .setMockMethodCallHandler(MethodChannel(name), (_) async => null);
    }
  });

  Future<void> show(WidgetTester t, Widget screen, Size size, Brightness b) async {
    t.view.devicePixelRatio = 3;
    t.view.physicalSize = size * 3;
    addTearDown(t.view.reset);
    await t.pumpWidget(RepaintBoundary(
      key: root,
      child: MaterialApp(debugShowCheckedModeBanner: false, theme: Sol.theme(b, fontFamily: 'Roboto'), home: screen),
    ));
    await t.pump(const Duration(milliseconds: 100));
    await t.pump(const Duration(milliseconds: 1900));
  }

  Future<void> shot(WidgetTester t, String name) async {
    expect(t.takeException(), isNull, reason: name);
    if (out == null) return;
    await t.runAsync(() async {
      final image = await (root.currentContext!.findRenderObject()! as RenderRepaintBoundary).toImage(pixelRatio: 3);
      final png = await image.toByteData(format: ui.ImageByteFormat.png);
      File('$out/$name.png')
        ..parent.createSync(recursive: true)
        ..writeAsBytesSync(png!.buffer.asUint8List());
    });
  }

  final pcs = [pc('거실 PC', 10), pc('작업실 노트북', 24)];

  for (final lang in ['ko', 'en']) {
    final home = lang == 'ko' ? '거실 PC' : 'Living room PC';
    final pcs = [pc(home, 10), pc(lang == 'ko' ? '작업실 노트북' : 'Studio laptop', 24)];
    for (final b in Brightness.values) {
      for (final MapEntry(key: sizeName, value: size) in sizes.entries) {
        testWidgets('$lang ${b.name} $sizeName', (t) async {
          final settings = TestSettings()..language = lang;
          String n(String s) => '$lang-${b.name}-$sizeName-$s';
          Future<void> page(String name, Widget w) async {
            await show(t, w, size, b);
            await shot(t, n(name));
            await t.pumpWidget(const SizedBox());
          }

          await page('welcome', WelcomeScreen(settings: settings));
          await page('home', HomeScreen(settings: settings, store: MemoryStore(pcs)));
          await page('empty', HomeScreen(settings: settings, store: MemoryStore()));
          await page('settings', SettingsScreen(settings: settings));
          await page(
              'add',
              AddPcScreen(
                  settings: settings,
                  store: MemoryStore(),
                  search: () => Stream.fromIterable([FoundPc(home, '192.0.2.10', 47820)])));
          await page(
              'code',
              LinkScreen(
                  settings: settings,
                  store: MemoryStore(),
                  name: home,
                  link: (onCode) {
                    scheduleMicrotask(() => onCode('482913'));
                    return Completer<(PcConnection, SavedPc)>().future;
                  }));
          await page(
              'failed',
              LinkScreen(
                  settings: settings,
                  store: MemoryStore(),
                  name: home,
                  link: (_) async => throw const ConnectionFailure('unreachable')));

          final c = FakeConnection();
          await show(
              t,
              DisplayScreen(
                  connection: c,
                  pc: pcs.first,
                  store: MemoryStore(),
                  settings: settings,
                  // SOL_DESKTOP is a folder with pictures of sample PC content (store/desktop.html) used for store images.
                  picture: desktops[lang] == null ? const ColoredBox(color: Color(0xFF6FA7A2)) : RawImage(image: desktops[lang])),
              size,
              b);
          c.onLatency?.call(48); // Within the range measured on a real phone (13-155 ms).
          await t.pump(const Duration(milliseconds: 200));
          await shot(t, n('live'));
          await t.tap(find.byKey(const Key('keyboard')));
          await t.pump(const Duration(milliseconds: 400));
          await shot(t, n('keyboard'));
          await t.pumpWidget(const SizedBox());
          await t.pump(const Duration(seconds: 1));
        });
      }
    }
  }

  testWidgets('large text does not break the main screens', (t) async {
    final settings = TestSettings()..language = 'en';
    t.platformDispatcher.textScaleFactorTestValue = 1.6;
    addTearDown(t.platformDispatcher.clearTextScaleFactorTestValue);
    for (final w in [
      WelcomeScreen(settings: settings),
      HomeScreen(settings: settings, store: MemoryStore(pcs)),
      SettingsScreen(settings: settings),
    ]) {
      await show(t, w, sizes['phone']!, Brightness.light);
      expect(t.takeException(), isNull, reason: '$w');
      await t.pumpWidget(const SizedBox());
    }
  });

  group('pointer', () {
    Future<(FakeConnection, TestSettings)> live(WidgetTester t, PointerMode mode) async {
      final c = FakeConnection();
      final s = TestSettings()
        ..pointer = mode
        ..language = 'ko';
      await show(
          t,
          DisplayScreen(
              connection: c, pc: pcs.first, store: MemoryStore(), settings: s, picture: const SizedBox.expand()),
          const Size(960, 540),
          Brightness.dark);
      addTearDown(() async {
        await t.pumpWidget(const SizedBox());
        await t.pump(const Duration(seconds: 1));
      });
      return (c, s);
    }

    List<Object?> kinds(FakeConnection c) => [for (final e in c.sent) e['k']];

    testWidgets('home shows a PC as soon as it is saved behind it', (t) async {
    const channel = MethodChannel('plugins.it_nomads.com/flutter_secure_storage');
    final messenger = TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;
    final saved = <String, String>{};
    messenger.setMockMethodCallHandler(channel, (call) async {
      final args = call.arguments as Map<Object?, Object?>;
      if (call.method == 'write') saved[args['key']! as String] = args['value']! as String;
      return call.method == 'read' ? saved[args['key']] : null;
    });
    addTearDown(() => messenger.setMockMethodCallHandler(channel, (_) async => null));
    final store = PcStore();
    await show(t, HomeScreen(settings: TestSettings(), store: store), sizes['phone']!, Brightness.light);
    expect(find.byKey(const Key('connect')), findsNothing);
    await store.save(pc('Office', 1));
    await t.pump(const Duration(milliseconds: 100));
    expect(find.byKey(const Key('connect')), findsOneWidget);
  });

  testWidgets('tap clicks at the touched place', (t) async {
      final (c, _) = await live(t, PointerMode.touch);
      await t.tapAt(const Offset(240, 135));
      expect(kinds(c), ['move', 'down', 'up']);
      expect(c.sent[1]['x'], closeTo(.25, .001));
      expect(c.sent[1]['y'], closeTo(.25, .001));
      expect(c.sent[1]['b'], 0);
      await t.pumpWidget(const SizedBox());
    });

    testWidgets('hold right-clicks and does not also click', (t) async {
      final (c, _) = await live(t, PointerMode.touch);
      final g = await t.startGesture(const Offset(300, 200));
      await t.pump(const Duration(milliseconds: 600));
      await g.up();
      expect([for (final e in c.sent) (e['k'], e['b'])], [('move', null), ('down', 1), ('up', 1)]);
      await t.pumpWidget(const SizedBox());
    });

    testWidgets('trackpad moves relatively and never jumps', (t) async {
      final (c, _) = await live(t, PointerMode.trackpad);
      final g = await t.startGesture(const Offset(300, 200));
      for (var i = 0; i < 5; i++) {
        await g.moveBy(const Offset(10, 0));
      }
      await g.up();
      expect(kinds(c).toSet(), {'rel'});
      await t.pumpWidget(const SizedBox());
    });

    testWidgets('two fingers scroll without clicking', (t) async {
      final (c, _) = await live(t, PointerMode.touch);
      final a = await t.startGesture(const Offset(300, 200), pointer: 1);
      final b = await t.startGesture(const Offset(360, 200), pointer: 2);
      await a.moveBy(const Offset(0, 30));
      await a.up();
      await b.up();
      expect(kinds(c), ['move', 'wheel']);
      await t.pumpWidget(const SizedBox());
    });

    testWidgets('typing sends text, backspace and held modifiers', (t) async {
      final (c, _) = await live(t, PointerMode.touch);
      await t.tap(find.byKey(const Key('keyboard')));
      await t.pump(const Duration(milliseconds: 400));
      c.sent.clear();
      await t.enterText(find.byType(TextField), '\u200b안녕');
      expect(c.sent, [{'k': 'text', 's': '안녕'}]);
      c.sent.clear();
      await t.enterText(find.byType(TextField), '');
      expect([for (final e in c.sent) e['vk']], [8, 8]);
      c.sent.clear();
      await t.tap(find.text('Ctrl'));
      await t.pump();
      await t.tap(find.text('C'), warnIfMissed: false);
      expect([for (final e in c.sent) (e['vk'], e['d'])].first, (0xA2, true));
      await t.pumpWidget(const SizedBox());
      expect(c.sent.last, {'k': 'key', 'vk': 0xA2, 'd': false}, reason: 'no key stays held');
    });

    testWidgets('a dropped connection is restored by itself', (t) async {
      final first = FakeConnection(), second = FakeConnection();
      final answer = Completer<PcConnection>();
      final s = TestSettings()..language = 'ko';
      await show(
          t,
          DisplayScreen(
              connection: first,
              pc: pcs.first,
              store: MemoryStore(),
              settings: s,
              reconnect: () => answer.future,
              picture: const SizedBox.expand()),
          const Size(960, 540),
          Brightness.dark);
      first.close();
      await t.pump();
      await t.pump(const Duration(milliseconds: 50));
      expect(find.text(s.strings['live.reconnect']), findsOneWidget);
      answer.complete(second);
      await t.pump(const Duration(milliseconds: 100));
      await t.pump(const Duration(milliseconds: 100));
      expect(find.text(s.strings['live.reconnect']), findsNothing);
      await t.tapAt(const Offset(240, 135));
      expect(second.sent, isNotEmpty);
      await t.pumpWidget(const SizedBox());
    });
  });

  testWidgets('ad privacy is offered only where consent rules require it', (t) async {
    final settings = TestSettings()..language = 'en';
    final subs = SubscriptionService();
    addTearDown(() => AdService.privacyOptions.value = false);
    expect(AdService.ready.value, isFalse, reason: 'no ad request before consent is known');
    await show(t, SettingsScreen(settings: settings, subs: subs, ads: AdService(subs)), const Size(412, 4000), Brightness.light);
    expect(find.byKey(const Key('ad-privacy')), findsNothing);
    AdService.privacyOptions.value = true;
    await t.pump();
    expect(find.byKey(const Key('ad-privacy')), findsOneWidget);
    await t.pumpWidget(const SizedBox());
  });

  // Real fonts per script, so that text widths match a phone. Languages without spaces may break anywhere.
  testWidgets('every language fits on a small phone', (t) async {
    const w = String.fromEnvironment('SOL_FONTS', defaultValue: r'C:\Windows\Fonts');
    final roboto = '${Platform.environment['FLUTTER_ROOT']}/bin/cache/artifacts/material_fonts';
    const scripts = {'ar': 'segoeui.ttf', 'hi': 'Nirmala.ttf', 'th': 'LeelawUI.ttf', 'ko': 'malgun.ttf', 'ja': 'YuGothM.ttc', 'zh_CN': 'msyh.ttc', 'zh_TW': 'msjh.ttc'};
    final broken = <String>[];
    AdService.privacyOptions.value = true;
    addTearDown(() => AdService.privacyOptions.value = false);
    for (final lang in Strings.languages.keys) {
      final files = scripts[lang] == null
          ? ['$roboto/Roboto-Regular.ttf', '$roboto/Roboto-Medium.ttf', '$roboto/Roboto-Bold.ttf']
          : ['$w\\${scripts[lang]}'];
      final found = files.where((f) => File(f).existsSync()).toList();
      final family = 'fit-$lang';
      await t.runAsync(() async {
        final l = FontLoader(family);
        for (final f in found) {
          l.addFont(File(f).readAsBytes().then(ByteData.sublistView));
        }
        await l.load();
      });
      final settings = TestSettings()..language = lang;
      final screens = <String, Widget Function()>{
        'subscription': () => SubscriptionScreen(settings: settings, subs: SubscriptionService(allowRemotePromo: true)),
        'settings': () {
          final subs = SubscriptionService();
          return SettingsScreen(settings: settings, subs: subs, ads: AdService(subs));
        },
        'home': () => HomeScreen(settings: settings, store: MemoryStore(pcs)),
        'failed': () => LinkScreen(
            settings: settings,
            store: MemoryStore(),
            name: 'Living room PC',
            link: (_) async => throw const ConnectionFailure('identity_changed')),
      };
      t.view.devicePixelRatio = 3;
      addTearDown(t.view.reset);
      for (final (width, MapEntry(:key, :value)) in [for (final w in [320.0, 412.0]) for (final e in screens.entries) (w, e)]) {
        t.view.physicalSize = Size(width, 4000) * 3;
        await t.pumpWidget(MaterialApp(
          theme: Sol.theme(Brightness.dark, fontFamily: found.isEmpty ? 'Roboto' : family),
          home: Directionality(textDirection: settings.strings.isRtl ? TextDirection.rtl : TextDirection.ltr, child: value()),
        ));
        await t.pump(const Duration(seconds: 2));
        final e = t.takeException();
        if (e != null) broken.add('$lang $key $width: $e');
        if (found.isNotEmpty && !const {'ja', 'zh_CN', 'zh_TW', 'th', 'ko'}.contains(lang)) {
          for (final p in t.renderObjectList<RenderParagraph>(find.byType(RichText))) {
            final text = p.text.toPlainText();
            for (final m in RegExp(r'[^\s\-/]+').allMatches(text)) {
              final tops = {
                for (final b in p.getBoxesForSelection(TextSelection(baseOffset: m.start, extentOffset: m.end))) b.top.round()
              };
              final lines = tops.toList()..sort();
              if (lines.length > 1 && lines.last - lines.first > 8) broken.add('$lang $key $width: "${m[0]}" splits in "$text"');
            }
          }
        }
        await t.pumpWidget(const SizedBox());
        await t.pump(const Duration(seconds: 1));
      }
    }
    expect(broken, isEmpty, reason: broken.join('\n'));
  });

  test('every language has every text', () {
    final want = Strings.tables['en']!.keys.toSet();
    for (final MapEntry(:key, :value) in Strings.tables.entries) {
      expect(value.keys.toSet(), want, reason: key);
      expect(value.values.every((v) => v.trim().isNotEmpty), isTrue, reason: key);
    }
  });

  test('addresses', () {
    expect(parseAddress(' 192.0.2.10 '), ('192.0.2.10', 47820));
    expect(parseAddress('my-pc.local:5000'), ('my-pc.local', 5000));
    for (final bad in ['', '192.168.0', '192.168.0.999', 'a b', 'pc:99999', 'pc:0', 'http://pc']) {
      expect(parseAddress(bad), isNull, reason: bad);
    }
  });

  test('QR pairing URI parser validates host, port, fingerprint and secret', () {
    final fp = 'a' * 64;
    const secretB64 = 'AAAAAAAAAAAAAAAAAAAAAA'; // 16 zero bytes base64url
    final ok = parseQrPayload('soldisplay://pair?h=192.0.2.10&p=47820&f=$fp&s=$secretB64');
    expect(ok, isNotNull);
    expect(ok!.host, '192.0.2.10');
    expect(ok.port, 47820);
    expect(ok.fingerprint, fp);
    expect(ok.secret.length, 16);
    expect(parseQrPayload('https://example.com'), isNull);
    expect(parseQrPayload('soldisplay://pair?h=192.0.2.10&p=0&f=$fp&s=$secretB64'), isNull);
    expect(parseQrPayload('soldisplay://pair?h=192.0.2.10&p=47820&f=short&s=$secretB64'), isNull);
    expect(parseQrPayload('soldisplay://pair?h=192.0.2.10&p=47820&f=$fp&s=AQID'), isNull);
  });

  test('Firebase force-update semver comparison', () {
    expect(FirebaseService.isVersionLower('1.0.0', '1.0.1'), isTrue);
    expect(FirebaseService.isVersionLower('1.0.0', '1.0.0'), isFalse);
    expect(FirebaseService.isVersionLower('1.2.0', '1.1.9'), isFalse);
    expect(FirebaseService.isVersionLower('0.9.5+3', '1.0.0'), isTrue);
  });

  test('Free vs Premium gates and remote promo verification (PBKDF2 + revocation)', () async {
    final subs = SubscriptionService();
    // Free tier caps: extended monitor free, max 720p30, basic touch only, 1 device.
    expect(subs.isPremium, isFalse);
    expect(subs.maxWidth, 1280);
    expect(subs.maxHeight, 720);
    expect(subs.maxFps, 30);
    expect(subs.allowTrackpad, isFalse);
    expect(subs.allowKeyboard, isFalse);
    expect(subs.allowMultiDevice, isFalse);

    // Synthetic unit-test-only promo code (never a real production code).
    const salt = 'unit-test-salt-hex-0123456789abcdef';
    final expected = SubscriptionService.derivePromoVerifier('synthetic-test-code', salt, iterations: 1000);
    final cfg = PromoRemoteConfig(
      enabled: true,
      salt: salt,
      expectedHashHex: expected,
      iterations: 1000,
      revokedBeforeUnix: 0,
    );

    // Disabled config rejects even valid code.
    final disabledErr = await subs.redeemPromoCode(
      'synthetic-test-code',
      overrideConfig: PromoRemoteConfig(
        enabled: false,
        salt: salt,
        expectedHashHex: expected,
        iterations: 1000,
        revokedBeforeUnix: 0,
      ),
    );
    expect(disabledErr, 'promo_disabled');
    expect(subs.isPremium, isFalse);

    // Wrong code rejected.
    expect(await subs.redeemPromoCode('wrong-code', overrideConfig: cfg), 'promo_invalid');
    expect(subs.isPremium, isFalse);

    // Valid remote code unlocks all Premium features & ad removal.
    expect(await subs.redeemPromoCode('  SYNTHETIC-TEST-CODE ', overrideConfig: cfg), isNull);
    expect(subs.isPremium, isTrue);
    expect(subs.isPromoActive, isTrue);
    expect(subs.isAdFree, isTrue);
    expect(subs.maxHeight, 2160);
    expect(subs.maxFps, 60);
    expect(subs.allowTrackpad, isTrue);
    expect(subs.allowKeyboard, isTrue);
    expect(subs.allowMultiDevice, isTrue);

    // Clear / deactivate restores Free tier cleanly.
    await subs.clearPromo();
    expect(subs.isPremium, isFalse);
    expect(subs.isAdFree, isFalse);

    // Several codes can be valid at once, each listed by its own hash.
    final second = SubscriptionService.derivePromoVerifier('second-test-code', salt, iterations: 1000);
    final both = PromoRemoteConfig(
      enabled: true,
      salt: salt,
      expectedHashHex: '$expected, $second',
      iterations: 1000,
      revokedBeforeUnix: 0,
    );
    expect(await subs.redeemPromoCode('wrong-code', overrideConfig: both), 'promo_invalid');
    for (final code in ['synthetic-test-code', 'second-test-code']) {
      expect(await subs.redeemPromoCode(code, overrideConfig: both), isNull);
      expect(subs.isPremium, isTrue);
      await subs.clearPromo();
    }

    // iOS policy: custom remote promo unlock is disabled on iOS (Apple Subscriptions & Offer Codes only).
    final iosSubs = SubscriptionService(allowRemotePromo: false);
    expect(await iosSubs.redeemPromoCode('synthetic-test-code', overrideConfig: cfg), 'promo_disabled');
    expect(iosSubs.isPremium, isFalse);
    expect(iosSubs.isPromoActive, isFalse);
  });

  test('Every display size stays selectable, once, at its highest rate', () {
    final sizes = displaySizes([
      for (final (w, h) in [(2560, 1440), (2436, 1125), (2340, 1080), (1080, 2340), (1080, 1920), (1920, 1080), (1280, 720)])
        for (final fps in [60, 30]) (w: w, h: h, fps: fps),
    ]);
    expect(sizes, hasLength(7));
    expect(sizes, contains((w: 1920, h: 1080, fps: 60)));
    expect(sizes, contains((w: 1280, h: 720, fps: 60)));
  });

  test('An expired subscription ends, an unreachable store keeps it', () async {
    Set<String>? active = {SubscriptionService.weeklyProductId};
    final subs = SubscriptionService(activeProducts: () async => active);
    await subs.refreshSubscription();
    expect(subs.isPremium, isTrue);
    active = null;
    await subs.refreshSubscription();
    expect(subs.isPremium, isTrue);
    active = {'some_other_product'};
    await subs.refreshSubscription();
    expect(subs.isPremium, isFalse);
    expect(subs.activeProductId, isNull);
  });

  testWidgets('iOS hides custom promo input while Android shows it', (t) async {
    final settings = TestSettings()..language = 'ko';
    final iosSubs = SubscriptionService(allowRemotePromo: false);
    await show(t, SubscriptionScreen(settings: settings, subs: iosSubs), const Size(412, 2000), Brightness.dark);
    expect(find.byKey(const Key('promo-input')), findsNothing);
    await t.pumpWidget(const SizedBox());

    final androidSubs = SubscriptionService(allowRemotePromo: true);
    await show(t, SubscriptionScreen(settings: settings, subs: androidSubs), const Size(412, 2000), Brightness.dark);
    expect(find.byKey(const Key('promo-input')), findsOneWidget);
    await t.pumpWidget(const SizedBox());
  });

  // App Store Connect asks for a picture of the plans, 1290x2796.
  testWidgets('iPhone shows all three plans', (t) async {
    final settings = TestSettings()..language = 'en';
    await show(t, SubscriptionScreen(settings: settings, subs: SubscriptionService(allowRemotePromo: false)),
        const Size(430, 932), Brightness.dark);
    await t.scrollUntilVisible(find.textContaining('1,900'), 200, scrollable: find.byType(Scrollable).first);
    await t.pump(const Duration(milliseconds: 500));
    expect(find.textContaining('35,000'), findsOneWidget);
    expect(find.textContaining('3,900'), findsOneWidget);
    await shot(t, 'ios-plans');
    await t.pumpWidget(const SizedBox());
  });

  testWidgets('Arabic RTL and SubscriptionScreen render without overflow', (t) async {
    final settings = TestSettings()..language = 'ar';
    expect(settings.strings.isRtl, isTrue);
    final subs = SubscriptionService();
    for (final w in [
      WelcomeScreen(settings: settings),
      HomeScreen(settings: settings, store: MemoryStore(pcs), subs: subs),
      SettingsScreen(settings: settings, subs: subs),
      SubscriptionScreen(settings: settings, subs: subs),
    ]) {
      await show(t, Directionality(textDirection: TextDirection.rtl, child: w), sizes['phone']!, Brightness.dark);
      expect(t.takeException(), isNull, reason: '$w');
      await t.pumpWidget(const SizedBox());
    }
    final koSettings = TestSettings()..language = 'ko';
    await show(t, SubscriptionScreen(settings: koSettings, subs: subs), sizes['phone']!, Brightness.dark);
    await shot(t, 'ko-dark-phone-subscription');
    await t.pumpWidget(const SizedBox());
  });
}
