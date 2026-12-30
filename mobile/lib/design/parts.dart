import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import 'theme.dart';

/// The lake-coloured stage behind the brand picture.
class LakeStage extends StatelessWidget {
  const LakeStage({super.key, required this.child});
  final Widget child;
  @override
  Widget build(BuildContext context) => AnnotatedRegion<SystemUiOverlayStyle>(
        value: SystemUiOverlayStyle.light,
        child: DecoratedBox(
          decoration: const BoxDecoration(
            gradient: LinearGradient(
              begin: Alignment.topCenter,
              end: Alignment.bottomCenter,
              colors: [Sol.lakeLift, Sol.lake, Sol.lakeDeep],
              stops: [0, .5, 1],
            ),
          ),
          child: child,
        ),
      );
}

/// A choice among a few short options with a sliding highlight.
class Segments<T> extends StatelessWidget {
  const Segments({super.key, required this.options, required this.value, required this.onChanged});
  final Map<T, String> options;
  final T value;
  final ValueChanged<T> onChanged;

  @override
  Widget build(BuildContext context) {
    final c = Theme.of(context).colorScheme;
    final keys = options.keys.toList();
    final i = keys.indexOf(value);
    final x = keys.length < 2 ? 0.0 : -1 + 2 * i / (keys.length - 1);
    final still = MediaQuery.disableAnimationsOf(context);
    return Container(
      constraints: const BoxConstraints(minHeight: 48),
      padding: const EdgeInsets.all(4),
      decoration: BoxDecoration(color: c.surfaceContainer, borderRadius: BorderRadius.circular(14)),
      child: IntrinsicHeight(
        child: Stack(children: [
          Positioned.fill(
            child: AnimatedAlign(
              alignment: AlignmentDirectional(x, 0),
              duration: Duration(milliseconds: still ? 0 : 220),
              curve: Curves.easeOutCubic,
              child: FractionallySizedBox(
                widthFactor: 1 / keys.length,
                heightFactor: 1,
                child: DecoratedBox(
                  decoration: BoxDecoration(
                    color: Theme.of(context).brightness == Brightness.dark ? const Color(0xFF2A444C) : Colors.white,
                    borderRadius: BorderRadius.circular(11),
                    boxShadow: const [BoxShadow(color: Color(0x1F07262F), blurRadius: 6, offset: Offset(0, 1))],
                  ),
                ),
              ),
            ),
          ),
          Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            for (final k in keys)
              Expanded(
                child: Semantics(
                  button: true,
                  selected: k == value,
                  inMutuallyExclusiveGroup: true,
                  child: InkWell(
                    borderRadius: BorderRadius.circular(11),
                    onTap: () {
                      HapticFeedback.selectionClick();
                      onChanged(k);
                    },
                    child: Center(
                      child: Padding(
                        padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 9),
                        child: Text(
                          options[k]!,
                          textAlign: TextAlign.center,
                          style: TextStyle(
                            fontSize: 15,
                            fontWeight: FontWeight.w600,
                            color: k == value ? c.onSurface : c.onSurfaceVariant,
                          ),
                        ),
                      ),
                    ),
                  ),
                ),
              ),
          ]),
        ]),
      ),
    );
  }
}

/// Keeps content readable on tablets and lets short screens scroll.
class Column560 extends StatelessWidget {
  const Column560({super.key, required this.children, this.padding = const EdgeInsets.fromLTRB(24, 8, 24, 32)});
  final List<Widget> children;
  final EdgeInsets padding;
  @override
  Widget build(BuildContext context) => SafeArea(
        top: false,
        child: Align(
          alignment: Alignment.topCenter,
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 608),
            child: ListView(padding: padding, children: children),
          ),
        ),
      );
}
