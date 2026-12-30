import 'dart:io';
import 'dart:ui' as ui;

import 'package:flutter/rendering.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sol_display/design/two_screens.dart';

/// Draws every launcher icon from the one brand painter: flutter test tool/render_icons_test.dart
void main() {
  testWidgets('brand picture', (t) async {
    final key = GlobalKey();
    t.view.devicePixelRatio = 1;
    t.view.physicalSize = const Size(950, 500);
    await t.pumpWidget(Center(child: RepaintBoundary(key: key, child: const TwoScreens())));
    await t.runAsync(() async {
      final image = await (key.currentContext!.findRenderObject()! as RenderRepaintBoundary).toImage(pixelRatio: 2);
      final png = await image.toByteData(format: ui.ImageByteFormat.png);
      File('../brand/two-screens.png')
        ..parent.createSync(recursive: true)
        ..writeAsBytesSync(png!.buffer.asUint8List());
    });
  });

  testWidgets('icons', (t) async {
    await t.runAsync(() async {
      Future<void> save(String path, int px, {bool plate = true, double scale = 1}) async {
        // Drawn at 4x and reduced, so small icons stay crisp.
        final r = ui.PictureRecorder();
        final c = Canvas(r)..scale(4);
        SolMarkPainter(plate: plate, scale: scale).paint(c, Size.square(px.toDouble()));
        final big = await r.endRecording().toImage(px * 4, px * 4);
        final r2 = ui.PictureRecorder();
        Canvas(r2).drawImageRect(big, Rect.fromLTWH(0, 0, px * 4.0, px * 4.0),
            Rect.fromLTWH(0, 0, px.toDouble(), px.toDouble()), Paint()..filterQuality = FilterQuality.medium);
        final small = await r2.endRecording().toImage(px, px);
        final png = await small.toByteData(format: ui.ImageByteFormat.png);
        File(path)
          ..parent.createSync(recursive: true)
          ..writeAsBytesSync(png!.buffer.asUint8List());
      }

      const res = 'android/app/src/main/res';
      for (final (name, k) in const [('mdpi', 1.0), ('hdpi', 1.5), ('xhdpi', 2.0), ('xxhdpi', 3.0), ('xxxhdpi', 4.0)]) {
        await save('$res/mipmap-$name/ic_launcher.png', (48 * k).round());
        // Adaptive icons show only the middle 66 of 108 units.
        await save('$res/mipmap-$name/ic_launcher_foreground.png', (108 * k).round(), plate: false, scale: .68);
      }
      const ios = 'ios/Runner/Assets.xcassets/AppIcon.appiconset';
      for (final f in Directory(ios).listSync().whereType<File>().where((f) => f.path.endsWith('.png'))) {
        final m = RegExp(r'-([\d.]+)x[\d.]+@(\d)x').firstMatch(f.path)!;
        await save(f.path, (double.parse(m[1]!) * int.parse(m[2]!)).round());
      }
      await save('../brand/icon-1024.png', 1024);
      await save('../brand/icon-512.png', 512);
      for (final px in [16, 20, 24, 32, 48, 64, 256]) {
        await save('../brand/windows/$px.png', px, scale: 1.12);
      }
    });
  });
}
