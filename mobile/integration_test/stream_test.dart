import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sol_display/app_settings.dart';
import 'package:sol_display/main.dart';
import 'package:sol_display/net/pc_store.dart';

/// Needs DevHost.exe on the computer; 10.0.2.2 is the emulator's name for it.
void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> until(WidgetTester t, Finder f, String what) async {
    for (var i = 0; i < 150; i++) {
      await t.pump(const Duration(milliseconds: 100));
      if (f.evaluate().isNotEmpty) return;
    }
    fail('Timed out waiting for $what');
  }

  Future<int> rendered() async =>
      (await const MethodChannel('sol/video').invokeMethod<int>('rendered'))!;

  Future<double> watch(WidgetTester t) async {
    final before = await rendered();
    final clock = Stopwatch()..start();
    while (clock.elapsedMilliseconds < 5000) {
      await t.pump(const Duration(milliseconds: 16));
    }
    return (await rendered() - before) * 1000 / clock.elapsedMilliseconds;
  }

  testWidgets('pairs, shows live video, reconnects without pairing', (t) async {
    final settings = AppSettings();
    await t.pumpWidget(SolDisplayApp(settings: settings, store: PcStore()));
    await until(t, find.byKey(const Key('start')), 'welcome');
    await t.tap(find.byKey(const Key('start')));
    await until(t, find.byKey(const Key('add')), 'home');
    await t.tap(find.byKey(const Key('add')));
    await until(t, find.byKey(const Key('address')), 'add PC');
    await t.enterText(find.byKey(const Key('address')), '10.0.2.2');
    await t.tap(find.byKey(const Key('pair')));
    await until(t, find.byKey(const Key('display')), 'video');
    final first = await watch(t);
    // ignore: avoid_print
    print('decoded and shown: ${first.toStringAsFixed(1)} fps');
    expect(await rendered(), greaterThan(0));

    await t.tap(find.byKey(const Key('disconnect')));
    await until(t, find.byKey(const Key('connect')), 'saved PC');
    final before = await rendered();
    await t.tap(find.byKey(const Key('connect')));
    await until(t, find.byKey(const Key('display')), 'video after reconnect');
    await watch(t);
    expect(await rendered(), greaterThan(before));

    await t.tap(find.byKey(const Key('disconnect')));
    await until(t, find.byKey(const Key('connect')), 'home again');
    for (final pc in await PcStore().load()) {
      await PcStore().remove(pc);
    }
  });
}
