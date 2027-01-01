import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';
import 'package:url_launcher/url_launcher.dart';

import '../app_settings.dart';
import '../design/parts.dart';
import '../services/ad_service.dart';
import '../services/firebase_service.dart';
import '../services/subscription_service.dart';
import '../strings.dart';
import 'subscription_screen.dart';

class SettingsScreen extends StatelessWidget {
  const SettingsScreen({super.key, required this.settings, this.subs, this.firebase, this.ads});
  final AppSettings settings;
  final SubscriptionService? subs;
  final FirebaseService? firebase;
  final AdService? ads;

  @override
  Widget build(BuildContext context) => ListenableBuilder(listenable: Listenable.merge([settings, AdService.privacyOptions]), builder: _content);

  Widget _content(BuildContext context, Widget? _) {
    final s = settings.strings;
    final theme = Theme.of(context);
    final c = theme.colorScheme, t = theme.textTheme;
    final quiet = t.bodyMedium!.copyWith(color: c.onSurfaceVariant);
    final downloadUrl = firebase?.pcDownloadUrl ?? FirebaseService.defaultPcDownloadUrl;

    Widget heading(String key) => Padding(
          padding: const EdgeInsets.only(top: 32, bottom: 14),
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

    final currentLangLabel = settings.language == null
        ? s['theme.system']
        : (Strings.languages[settings.language] ?? settings.language!);

    final isPremium = subs == null ? true : subs!.isPremium;
    void openPro() {
      if (subs == null) return;
      Navigator.of(context).push(
        MaterialPageRoute<void>(builder: (_) => SubscriptionScreen(settings: settings, subs: subs!)),
      );
    }

    return Scaffold(
      appBar: AppBar(backgroundColor: c.surface, scrolledUnderElevation: 0),
      bottomNavigationBar: subs == null ? null : SolBannerSlot(subs: subs!),
      body: Column560(children: [
        Text(s['set.title'], style: t.displaySmall),
        if (subs != null) ...[
          const SizedBox(height: 20),
          Material(
            color: c.surfaceContainerLow,
            borderRadius: BorderRadius.circular(18),
            clipBehavior: Clip.antiAlias,
            child: InkWell(
              onTap: openPro,
              child: Padding(
                padding: const EdgeInsets.all(18),
                child: Row(children: [
                  Icon(subs!.isPremium ? Icons.verified : Icons.workspace_premium_outlined, color: c.primary),
                  const SizedBox(width: 14),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(s['sub.nav'], style: t.titleMedium),
                      Text(subs!.isPremium ? s['sub.active'] : SubscriptionService.withSaving(s['sub.teaser'], subs!.yearlySaving), style: quiet),
                    ]),
                  ),
                  Icon(Icons.chevron_right, color: c.onSurfaceVariant),
                ]),
              ),
            ),
          ),
        ],
        heading('set.display'),
        choice(
            'set.quality',
            'set.quality.help',
            {
              for (final q in Quality.values)
                q: '${s['quality.${q.name}']}${!isPremium && q != Quality.smooth ? ' (PRO)' : ''}'
            },
            isPremium ? settings.quality : Quality.smooth, (v) {
          if (!isPremium && v != Quality.smooth) return openPro();
          settings.update((x) => x.quality = v);
        }),
        toggle('set.fill', 'set.fill.help', settings.fill, (v) => settings.update((x) => x.fill = v)),
        toggle('set.stats', null, settings.showStats, (v) => settings.update((x) => x.showStats = v)),
        heading('set.gestures'),
        choice(
            'set.input',
            'set.input.help',
            {
              PointerMode.touch: s['live.touch'],
              PointerMode.trackpad: '${s['live.trackpad']}${!isPremium ? ' (PRO)' : ''}',
            },
            isPremium ? settings.pointer : PointerMode.touch, (v) {
          if (!isPremium && v == PointerMode.trackpad) return openPro();
          settings.update((x) => x.pointer = v);
        }),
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
              // Short texts keep their width; long ones wrap instead of running off a narrow phone.
              ConstrainedBox(
                constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * .4),
                child: Text(s['gesture.$key.do'], textAlign: TextAlign.end, style: t.bodyLarge!.copyWith(color: c.onSurfaceVariant)),
              ),
            ]),
          ),
        heading('set.look'),
        Segments<ThemeChoice>(
          options: {for (final v in ThemeChoice.values) v: s['theme.${v.name}']},
          value: settings.theme,
          onChanged: (v) => settings.update((x) => x.theme = v),
        ),
        heading('set.language'),
        Material(
          color: c.surfaceContainerLow,
          borderRadius: BorderRadius.circular(16),
          clipBehavior: Clip.antiAlias,
          child: InkWell(
            key: const Key('language-picker'),
            onTap: () => _pickLanguage(context),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 16),
              child: Row(children: [
                Icon(Icons.language, color: c.primary),
                const SizedBox(width: 14),
                Expanded(child: Text(currentLangLabel, style: t.titleMedium)),
                Icon(Icons.expand_more, color: c.onSurfaceVariant),
              ]),
            ),
          ),
        ),
        heading('set.pc.title'),
        Material(
          color: c.surfaceContainerLow,
          borderRadius: BorderRadius.circular(18),
          child: Padding(
            padding: const EdgeInsets.all(18),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Text(s['set.pc.body'], style: quiet),
              const SizedBox(height: 10),
              SelectableText(downloadUrl, style: t.bodyMedium!.copyWith(color: c.primary, fontWeight: FontWeight.w600)),
              const SizedBox(height: 12),
              LayoutBuilder(builder: (context, box) {
                const tight = EdgeInsets.symmetric(horizontal: 12);
                final copy = OutlinedButton.icon(
                  style: OutlinedButton.styleFrom(padding: tight),
                  onPressed: () {
                    Clipboard.setData(ClipboardData(text: downloadUrl));
                    ScaffoldMessenger.of(context).showSnackBar(
                      SnackBar(behavior: SnackBarBehavior.floating, content: Text(s['set.pc.copied'])),
                    );
                  },
                  icon: const Icon(Icons.copy, size: 18),
                  label: Text(s['set.pc.copy']),
                );
                final open = FilledButton.icon(
                  style: FilledButton.styleFrom(padding: tight),
                  onPressed: () => launchUrl(Uri.parse(downloadUrl), mode: LaunchMode.externalApplication),
                  icon: const Icon(Icons.open_in_new, size: 18),
                  label: Text(s['set.pc.open']),
                );
                // Side by side a long word would break in the middle on a narrow phone.
                if (box.maxWidth < 300) {
                  return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [copy, const SizedBox(height: 10), open]);
                }
                return Row(children: [Expanded(child: copy), const SizedBox(width: 10), Expanded(child: open)]);
              }),
            ]),
          ),
        ),
        const SizedBox(height: 32),
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Icon(Icons.lock_outline, size: 20, color: c.onSurfaceVariant),
          const SizedBox(width: 12),
          Expanded(child: Text(s['set.privacy'], style: quiet)),
        ]),
        if (ads != null && AdService.privacyOptions.value)
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextButton(
              key: const Key('ad-privacy'),
              onPressed: ads!.showPrivacyOptions,
              child: Text(s['set.ads.privacy']),
            ),
          ),
      ]),
    );
  }

  void _pickLanguage(BuildContext context) {
    final s = settings.strings;
    showModalBottomSheet<void>(
      context: context,
      showDragHandle: true,
      builder: (ctx) => SafeArea(
        child: ListView(
          shrinkWrap: true,
          children: [
            ListTile(
              title: Text(s['theme.system']),
              trailing: settings.language == null ? const Icon(Icons.check) : null,
              onTap: () {
                settings.update((x) => x.language = null);
                Navigator.of(ctx).pop();
              },
            ),
            for (final entry in Strings.languages.entries)
              ListTile(
                title: Text(entry.value),
                trailing: settings.language == entry.key ? const Icon(Icons.check) : null,
                onTap: () {
                  settings.update((x) => x.language = entry.key);
                  Navigator.of(ctx).pop();
                },
              ),
          ],
        ),
      ),
    );
  }
}
