import 'dart:math';
import 'dart:ui' as ui;

import 'package:material_ui/material_ui.dart';

/// The brand picture: one sunrise shown by a PC monitor and a phone standing next to it.
///
/// [sun] moves the sun from the middle of the monitor (0) onto the phone (1).
/// [phone] is how awake the phone's screen is.
class TwoScreens extends StatelessWidget {
  const TwoScreens({super.key, this.sun = 0.62, this.phone = 1, this.label});
  final double sun, phone;
  final String? label;

  @override
  Widget build(BuildContext context) => Semantics(
        image: label != null,
        label: label,
        child: AspectRatio(
          aspectRatio: 1.9,
          child: RepaintBoundary(child: CustomPaint(painter: _ScreensPainter(sun, phone))),
        ),
      );
}

class _ScreensPainter extends CustomPainter {
  const _ScreensPainter(this.sun, this.phone);
  final double sun, phone;

  @override
  void paint(Canvas canvas, Size size) {
    final u = size.width / 100; // one unit = 1% of the width
    final desk = 49.0 * u;
    final monitor = Rect.fromLTWH(1 * u, 3 * u, 62 * u, 37 * u);
    final handset = Rect.fromLTWH(67.5 * u, 26.2 * u, 31.5 * u, 15.6 * u);

    // Shadows on the desk.
    final shadow = Paint()..color = const Color(0x38000000);
    canvas.drawOval(Rect.fromCenter(center: Offset(monitor.center.dx, desk), width: 34 * u, height: 2.4 * u), shadow);
    canvas.drawOval(Rect.fromCenter(center: Offset(handset.center.dx, desk), width: 25 * u, height: 2 * u), shadow);

    // Monitor stand.
    final metal = Paint()
      ..shader = ui.Gradient.linear(Offset(0, monitor.bottom), Offset(0, desk),
          const [Color(0xFF6F8B92), Color(0xFFD3DFE1)]);
    canvas.drawPath(
        Path()
          ..moveTo(monitor.center.dx - 4.4 * u, monitor.bottom)
          ..lineTo(monitor.center.dx + 4.4 * u, monitor.bottom)
          ..lineTo(monitor.center.dx + 5.4 * u, desk - 1.2 * u)
          ..lineTo(monitor.center.dx - 5.4 * u, desk - 1.2 * u)
          ..close(),
        metal);
    canvas.drawRRect(
        RRect.fromRectAndRadius(
            Rect.fromCenter(center: Offset(monitor.center.dx, desk - .8 * u), width: 25 * u, height: 1.6 * u),
            Radius.circular(.8 * u)),
        Paint()..color = const Color(0xFFDCE6E8));

    // Phone stand: a small wedge the phone leans on.
    canvas.drawPath(
        Path()
          ..moveTo(handset.center.dx - 7 * u, handset.bottom - 1 * u)
          ..lineTo(handset.center.dx + 7 * u, handset.bottom - 1 * u)
          ..lineTo(handset.center.dx + 9.5 * u, desk)
          ..lineTo(handset.center.dx - 9.5 * u, desk)
          ..close(),
        metal);

    final view = Rect.fromLTRB(monitor.left, monitor.top, handset.right, monitor.bottom + 3 * u);
    _device(canvas, monitor, 2.2 * u, 1.0 * u, u, view, 1);
    _device(canvas, handset, 2.9 * u, .8 * u, u, view, phone.clamp(0, 1));
  }

  void _device(Canvas canvas, Rect body, double radius, double bezel, double u, Rect view, double on) {
    final outer = RRect.fromRectAndRadius(body, Radius.circular(radius));
    canvas.drawRRect(
        outer,
        Paint()
          ..shader = ui.Gradient.linear(body.topLeft, body.bottomRight, const [Color(0xFF33474D), Color(0xFF0A171B)]));
    canvas.drawRRect(
        outer.deflate(.12 * u),
        Paint()
          ..style = PaintingStyle.stroke
          ..strokeWidth = .24 * u
          ..color = const Color(0x66E3F0F2));
    final glass = RRect.fromRectAndRadius(body.deflate(bezel), Radius.circular(max(0, radius - bezel)));
    canvas.save();
    canvas.clipRRect(glass);
    canvas.drawRect(body, Paint()..color = const Color(0xFF061317));
    if (on > 0) {
      canvas.saveLayer(body, Paint()..color = Colors.white.withValues(alpha: on));
      _sunrise(canvas, view, u);
      canvas.restore();
    }
    canvas.restore();
  }

  void _sunrise(Canvas canvas, Rect v, double u) {
    final horizon = v.top + v.height * .80;
    canvas.drawRect(
        v,
        Paint()
          ..shader = ui.Gradient.linear(v.topCenter, Offset(v.center.dx, horizon), const [
            Color(0xFF1B6C82), Color(0xFF6FA7A2), Color(0xFFF9AE62), Color(0xFFF07A45),
          ], const [0, .42, .78, 1]));
    final c = Offset(ui.lerpDouble(v.left + 30 * u, v.right - 14 * u, sun)!, horizon - 5 * u);
    canvas.drawCircle(c, 30 * u,
        Paint()..shader = ui.Gradient.radial(c, 30 * u, const [Color(0xB3FFE9B0), Color(0x00FFE9B0)]));
    canvas.drawCircle(c, 13.5 * u,
        Paint()..shader = ui.Gradient.linear(c.translate(0, -10 * u), c.translate(0, 10 * u), const [Color(0xFFFFFDF4), Color(0xFFFFE9A6)]));

    // Far and near hills, continuous from one screen to the next.
    Path hill(double base, double height, double phase, double waves) {
      final p = Path()..moveTo(v.left, v.bottom);
      for (var i = 0; i <= 60; i++) {
        final x = v.left + v.width * i / 60;
        final y = base - height * (.55 + .45 * sin(phase + i / 60 * waves * pi));
        p.lineTo(x, y);
      }
      return p
        ..lineTo(v.right, v.bottom)
        ..close();
    }

    canvas.drawPath(hill(horizon + 1.2 * u, 5.4 * u, .6, 3.4), Paint()..color = const Color(0xFFC96F4A));
    canvas.drawPath(hill(horizon + 3.4 * u, 4.6 * u, 2.7, 2.6), Paint()..color = const Color(0xFF7C4A4C));
    // Lake with the sun's reflection.
    final lake = Rect.fromLTRB(v.left, horizon + 1.6 * u, v.right, v.bottom);
    canvas.drawRect(
        lake,
        Paint()
          ..shader = ui.Gradient.linear(lake.topCenter, lake.bottomCenter, const [Color(0xFF1A5566), Color(0xFF0A2F3A)]));
    final glint = Paint()
      ..color = const Color(0xE6FFC765)
      ..strokeCap = StrokeCap.round
      ..strokeWidth = .55 * u;
    for (final (dy, half) in const [(1.3, 10.5), (2.9, 7.4), (4.5, 8.6), (6.1, 4.8)]) {
      canvas.drawLine(Offset(c.dx - half * u, lake.top + dy * u), Offset(c.dx + half * u, lake.top + dy * u), glint);
    }
  }

  @override
  bool shouldRepaint(_ScreensPainter old) => old.sun != sun || old.phone != phone;
}

/// The picture for upright phones: larger, with the monitor running off the left edge.
class TwoScreensBleed extends StatelessWidget {
  const TwoScreensBleed({super.key, required this.child, this.gutter = 24});
  final Widget child;
  final double gutter;
  @override
  Widget build(BuildContext context) => LayoutBuilder(builder: (context, box) {
        if (box.maxWidth >= 600) {
          return Center(
            child: Padding(
              padding: EdgeInsets.symmetric(horizontal: gutter),
              child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 620), child: child),
            ),
          );
        }
        // Short areas have no room to grow the picture, so it is shown whole there.
        final want = (box.maxWidth - gutter) * 1.3;
        final width = box.hasBoundedHeight && want / 1.9 > box.maxHeight ? box.maxHeight * 1.9 : want;
        if (width <= box.maxWidth - gutter * 2) return Center(child: SizedBox(width: width, child: child));
        return ClipRect(
          child: SizedBox(
            width: box.maxWidth,
            height: width / 1.9,
            child: OverflowBox(
              maxWidth: width,
              minWidth: width,
              alignment: Alignment.centerRight,
              child: Transform.translate(offset: Offset(-gutter, 0), child: child),
            ),
          ),
        );
      });
}

/// The app symbol: the same sun split over two screens.
class SolMark extends StatelessWidget {
  const SolMark({super.key, this.size = 28});
  final double size;
  @override
  Widget build(BuildContext context) =>
      ExcludeSemantics(
        child: ClipRRect(
          borderRadius: BorderRadius.circular(size * .26),
          child: CustomPaint(size: Size.square(size), painter: const SolMarkPainter(plate: true, scale: 1.1)),
        ),
      );
}

class SolMarkPainter extends CustomPainter {
  /// [plate] adds the icon's background; [scale] shrinks the symbol for masks that crop the edges.
  const SolMarkPainter({this.plate = false, this.scale = 1});
  final bool plate;
  final double scale;

  @override
  void paint(Canvas canvas, Size size) {
    final s = size.width;
    if (plate) {
      canvas.drawRect(
          Offset.zero & size,
          Paint()
            ..shader = ui.Gradient.linear(Offset.zero, Offset(0, s), const [Color(0xFF16627A), Color(0xFF07262F)]));
    }
    canvas.translate(s / 2, s / 2);
    canvas.scale(scale);
    canvas.translate(-s / 2, -s / 2);
    final big = RRect.fromRectAndRadius(Rect.fromLTRB(.115 * s, .235 * s, .585 * s, .765 * s), Radius.circular(.085 * s));
    final small = RRect.fromRectAndRadius(Rect.fromLTRB(.645 * s, .335 * s, .885 * s, .765 * s), Radius.circular(.075 * s));
    final c = Offset(.60 * s, .575 * s);
    for (final r in [big, small]) {
      canvas.save();
      canvas.clipRRect(r);
      canvas.drawRect(
          Offset.zero & size,
          Paint()
            ..shader = ui.Gradient.linear(Offset(0, .235 * s), Offset(0, .765 * s), const [Color(0xFFFFF4DA), Color(0xFFFFD48A)]));
      canvas.drawCircle(
          c,
          .205 * s,
          Paint()
            ..shader = ui.Gradient.linear(c.translate(0, -.2 * s), c.translate(0, .2 * s), const [Color(0xFFFFA62B), Color(0xFFF0562B)]));
      canvas.drawRect(Rect.fromLTRB(0, .645 * s, s, s), Paint()..color = const Color(0xFF0F5468));
      canvas.restore();
    }
  }

  @override
  bool shouldRepaint(SolMarkPainter old) => old.plate != plate || old.scale != scale;
}
