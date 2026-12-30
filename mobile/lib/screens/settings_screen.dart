import 'package:material_ui/material_ui.dart';

import '../app_settings.dart';
import '../design/parts.dart';
import '../strings.dart';

class SettingsScreen extends StatelessWidget {
  const SettingsScreen({super.key, required this.settings});
  final AppSettings settings;

  @override
  Widget build(BuildContext context) => ListenableBuilder(listenable: settings, builder: _content);

  Widget _content(BuildContext context, Widget? _) {
    final s = settings.strings;
    final theme = Theme.of(context);
    final c = theme.colorScheme, t = theme.textTheme;
    final quiet = t.bodyMedium!.copyWith(color: c.onSurfaceVariant);

    Widget heading(String key) => Padding(
          padding: const EdgeInsets.only(top: 36, bottom: 14),
          child: Text(s[key], style: t.titleLarge),
        );
    Widget choice<T>(String title, String? help, Map<T, String> options, T value, ValueChanged<T> set) => Padding(
          padding: const EdgeInsets.only(bottom: 22),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text(s[title], style: t.titleMedium),
            const SizedBox(height: 10),
            Segments<T>(options: options, value: value, onChanged: set),
            if (help != null) Padding(padding: const EdgeInsets.only(top: 8), child: Text(s[help], style: quiet)),
          ]),
        );
    Widget toggle(String title, String? help, bool value, ValueChanged<bool> set) => MergeSemantics(
          child: InkWell(
            borderRadius: BorderRadius.circular(12),
            onTap: () => set(!value),
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 10),
              child: Row(children: [
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(s[title], style: t.titleMedium),
                    if (help != null) Text(s[help], style: quiet),
                  ]),
                ),
                const SizedBox(width: 16),
                Switch(value: value, onChanged: set),
              ]),
            ),
          ),
        );

    return Scaffold(
      appBar: AppBar(backgroundColor: c.surface, scrolledUnderElevation: 0),
      body: Column560(children: [
        Text(s['set.title'], style: t.displaySmall),
        heading('set.display'),
        choice('set.quality', 'set.quality.help', {for (final q in Quality.values) q: s['quality.${q.name}']},
            settings.quality, (v) => settings.update((x) => x.quality = v)),
        toggle('set.fill', 'set.fill.help', settings.fill, (v) => settings.update((x) => x.fill = v)),
        toggle('set.stats', null, settings.showStats, (v) => settings.update((x) => x.showStats = v)),
        heading('set.gestures'),
        choice(
            'set.input',
            'set.input.help',
            {PointerMode.touch: s['live.touch'], PointerMode.trackpad: s['live.trackpad']},
            settings.pointer,
            (v) => settings.update((x) => x.pointer = v)),
        for (final (icon, key) in const [
          (Icons.touch_app_outlined, 'tap'),
          (Icons.ads_click, 'hold'),
          (Icons.open_with, 'drag'),
          (Icons.swap_vert, 'two'),
        ])
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 9),
            child: Row(children: [
              Icon(icon, size: 22, color: c.primary),
              const SizedBox(width: 14),
              Expanded(child: Text(s['gesture.$key'], style: t.bodyLarge)),
              const SizedBox(width: 12),
              Text(s['gesture.$key.do'], style: t.bodyLarge!.copyWith(color: c.onSurfaceVariant)),
            ]),
          ),
        heading('set.look'),
        Segments<ThemeChoice>(
          options: {for (final v in ThemeChoice.values) v: s['theme.${v.name}']},
          value: settings.theme,
          onChanged: (v) => settings.update((x) => x.theme = v),
        ),
        heading('set.language'),
        Segments<String?>(
          options: {null: s['theme.system'], ...Strings.languages},
          value: settings.language,
          onChanged: (v) => settings.update((x) => x.language = v),
        ),
        const SizedBox(height: 36),
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Icon(Icons.lock_outline, size: 20, color: c.onSurfaceVariant),
          const SizedBox(width: 12),
          Expanded(child: Text(s['set.privacy'], style: quiet)),
        ]),
      ]),
    );
  }
}
