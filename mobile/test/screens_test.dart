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
import 'package:sol_display/screens/settings_screen.dart';
import 'package:sol_display/screens/welcome_screen.dart';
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
    SavedPc(name: name, host: '192.168.0.$n', port: 47820, fingerprint: '$n', token: 'x');

const sizes = {
  'phone': Size(412, 846),
  'small': Size(320, 568),
  'land': Size(846, 412),
  'tablet': Size(1180, 820),
};

void main() {
  final out = Platform.environment['SOL_SHOTS'];
  final root = GlobalKey();

  ui.Image? desktop;
  setUpAll(() async {
    final sample = Platform.environment['SOL_DESKTOP'];
    if (sample != null) {
      final codec = await ui.instantiateImageCodec(File(sample).readAsBytesSync());
      desktop = (await codec.getNextFrame()).image;
    }
    Future<void> font(String family, List<String> files) async {
      final l = FontLoader(family);
      for (final f in files) {
        if (File(f).existsSync()) l.addFont(File(f).readAsBytes().then(ByteData.sublistView));
      }
      await l.load();
    }

    const w = r'C:\Windows\Fonts';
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
                  search: () => Stream.fromIterable([const FoundPc('거실 PC', '192.168.0.10', 47820)])));
          await page(
              'code',
              LinkScreen(
                  settings: settings,
                  store: MemoryStore(),
                  name: '거실 PC',
                  link: (onCode) {
                    scheduleMicrotask(() => onCode('482913'));
                    return Completer<(PcConnection, SavedPc)>().future;
                  }));
          await page(
              'failed',
              LinkScreen(
                  settings: settings,
                  store: MemoryStore(),
                  name: '거실 PC',
                  link: (_) async => throw const ConnectionFailure('unreachable')));

          final c = FakeConnection();
          await show(
              t,
              DisplayScreen(
                  connection: c,
                  pc: pcs.first,
                  store: MemoryStore(),
                  settings: settings,
                  // SOL_DESKTOP is a picture of sample PC content used for store images.
                  picture: desktop == null ? const ColoredBox(color: Color(0xFF6FA7A2)) : RawImage(image: desktop)),
              size,
              b);
          c.onLatency?.call(18);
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

  test('every language has every text', () {
    final want = Strings.tables['en']!.keys.toSet();
    for (final MapEntry(:key, :value) in Strings.tables.entries) {
      expect(value.keys.toSet(), want, reason: key);
      expect(value.values.every((v) => v.trim().isNotEmpty), isTrue, reason: key);
    }
  });

  test('addresses', () {
    expect(parseAddress(' 192.168.0.10 '), ('192.168.0.10', 47820));
    expect(parseAddress('my-pc.local:5000'), ('my-pc.local', 5000));
    for (final bad in ['', '192.168.0', '192.168.0.999', 'a b', 'pc:99999', 'pc:0', 'http://pc']) {
      expect(parseAddress(bad), isNull, reason: bad);
    }
  });
}
