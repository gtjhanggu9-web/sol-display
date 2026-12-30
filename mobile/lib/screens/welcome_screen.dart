import 'package:material_ui/material_ui.dart';

import '../app_settings.dart';
import '../design/parts.dart';
import '../design/theme.dart';
import '../design/two_screens.dart';

/// First launch: what the app does and the three things needed, on one screen.
class WelcomeScreen extends StatefulWidget {
  const WelcomeScreen({super.key, required this.settings});
  final AppSettings settings;
  @override
  State<WelcomeScreen> createState() => _WelcomeScreenState();
}

class _WelcomeScreenState extends State<WelcomeScreen> with SingleTickerProviderStateMixin {
  // The sun rises on the monitor once and crosses to the phone, which wakes up.
  late final _rise = AnimationController(vsync: this, duration: const Duration(milliseconds: 1800));

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (MediaQuery.disableAnimationsOf(context)) {
      _rise.value = 1;
    } else if (!_rise.isCompleted) {
      _rise.forward();
    }
  }

  @override
  void dispose() {
    _rise.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = widget.settings.strings;
    final t = Theme.of(context).textTheme;
    final picture = AnimatedBuilder(
      animation: _rise,
      builder: (context, _) => TwoScreens(
        sun: Curves.easeInOutCubic.transform(_rise.value) * .62,
        phone: const Interval(.35, .8, curve: Curves.easeOut).transform(_rise.value),
        label: s['picture'],
      ),
    );
    final words = Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
      Text(s['welcome.title'], style: t.displaySmall!.copyWith(color: Sol.onLake)),
      const SizedBox(height: 12),
      Text(s['welcome.body'], style: t.bodyLarge!.copyWith(color: Sol.onLakeQuiet)),
      const SizedBox(height: 28),
      Text(s['welcome.steps'], style: t.titleMedium!.copyWith(color: Sol.onLake)),
      const SizedBox(height: 12),
      for (final (icon, key) in const [
        (Icons.desktop_windows_outlined, 'welcome.step1'),
        (Icons.wifi, 'welcome.step2'),
        (Icons.verified_user_outlined, 'welcome.step3'),
      ])
        Padding(
          padding: const EdgeInsets.only(bottom: 14),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Icon(icon, size: 22, color: Sol.sun),
            const SizedBox(width: 14),
            Expanded(child: Text(s[key], style: t.bodyLarge!.copyWith(color: Sol.onLake, height: 1.4))),
          ]),
        ),
      const SizedBox(height: 14),
      SizedBox(
        width: double.infinity,
        child: FilledButton(
          key: const Key('start'),
          onPressed: () => widget.settings.update((x) => x.welcomed = true),
          child: Text(s['welcome.start']),
        ),
      ),
    ]);
    return Scaffold(
      backgroundColor: Sol.lake,
      body: LakeStage(
        child: SafeArea(
          child: LayoutBuilder(builder: (context, box) {
            if (box.maxWidth > box.maxHeight && box.maxWidth > 700) {
              return Padding(
                padding: const EdgeInsets.symmetric(horizontal: 48),
                child: Row(children: [
                  Expanded(flex: 6, child: picture),
                  const SizedBox(width: 48),
                  Expanded(flex: 5, child: Center(child: SingleChildScrollView(child: words))),
                ]),
              );
            }
            return SingleChildScrollView(
              child: ConstrainedBox(
                constraints: BoxConstraints(minHeight: box.maxHeight),
                child: Center(
                  child: ConstrainedBox(
                    constraints: const BoxConstraints(maxWidth: 560),
                    child: Padding(
                      padding: const EdgeInsets.symmetric(vertical: 24),
                      child: Column(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
                        Padding(
                            padding: const EdgeInsets.only(top: 28, bottom: 36), child: TwoScreensBleed(child: picture)),
                        Padding(padding: const EdgeInsets.symmetric(horizontal: 24), child: words),
                      ]),
                    ),
                  ),
                ),
              ),
            );
          }),
        ),
      ),
    );
  }
}
