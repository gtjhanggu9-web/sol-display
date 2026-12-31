import 'package:material_ui/material_ui.dart';

import '../app_settings.dart';
import '../design/parts.dart';
import '../design/theme.dart';
import '../design/two_screens.dart';
import '../net/pc_connection.dart';
import '../net/pc_store.dart';
import '../services/ad_service.dart';
import '../services/firebase_service.dart';
import '../services/subscription_service.dart';
import 'add_pc_screen.dart';
import 'link_screen.dart';
import 'settings_screen.dart';
import 'subscription_screen.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({
    super.key,
    required this.settings,
    required this.store,
    this.subs,
    this.firebase,
    this.ads,
  });
  final AppSettings settings;
  final PcStore store;
  final SubscriptionService? subs;
  final FirebaseService? firebase;
  final AdService? ads;
  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  List<SavedPc>? _pcs;

  @override
  void initState() {
    super.initState();
    // Pairing replaces the screen it was opened from, so the PC is saved after that push already returned.
    widget.store.addListener(_reload);
    _reload();
  }

  @override
  void dispose() {
    widget.store.removeListener(_reload);
    super.dispose();
  }

  Future<void> _reload() async {
    final pcs = await widget.store.load();
    if (mounted) setState(() => _pcs = pcs);
  }

  Future<void> _open(Widget screen) async {
    await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => screen));
    await _reload();
  }

  void _connect(SavedPc pc) =>
      _open(LinkScreen.saved(settings: widget.settings, store: widget.store, pc: pc, subs: widget.subs));
  void _add() => _open(AddPcScreen(settings: widget.settings, store: widget.store, subs: widget.subs));

  Future<void> _remove(SavedPc pc) async {
    final s = widget.settings.strings;
    final yes = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(s['pc.remove.title'].replaceFirst('{name}', pc.name)),
        content: Text(s['pc.remove.body']),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: Text(s['cancel'])),
          TextButton(
            onPressed: () => Navigator.pop(context, true),
            style: TextButton.styleFrom(foregroundColor: Theme.of(context).colorScheme.error),
            child: Text(s['delete']),
          ),
        ],
      ),
    );
    if (yes != true) return;
    await widget.store.remove(pc);
    await _reload();
  }

  Widget _menu(SavedPc pc, {required bool first, Color? color}) {
    final s = widget.settings.strings;
    return PopupMenuButton<String>(
      tooltip: s['home.more'],
      icon: Icon(Icons.more_horiz, color: color),
      onSelected: (v) async {
        if (v == 'remove') return _remove(pc);
        await widget.store.save(pc);
        await _reload();
      },
      itemBuilder: (_) => [
        if (!first) PopupMenuItem(value: 'first', child: Text(s['pc.first'])),
        PopupMenuItem(value: 'remove', child: Text(s['pc.remove'])),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    final s = widget.settings.strings;
    final t = Theme.of(context).textTheme;
    final pcs = _pcs;
    final main = pcs == null || pcs.isEmpty ? null : pcs.first;
    final subs = widget.subs;

    final bar = Padding(
      padding: const EdgeInsetsDirectional.fromSTEB(24, 8, 12, 0),
      child: Row(children: [
        const SolMark(size: 34),
        const SizedBox(width: 10),
        Expanded(child: Text('Sol Display', style: t.titleMedium!.copyWith(color: Sol.onLake))),
        if (subs != null)
          IconButton(
            tooltip: s['sub.nav'],
            color: Sol.sun,
            icon: Icon(subs.isAdFree ? Icons.verified : Icons.workspace_premium_outlined),
            onPressed: () => _open(SubscriptionScreen(settings: widget.settings, subs: subs)),
          ),
        IconButton(
          key: const Key('settings'),
          tooltip: s['home.settings'],
          color: Sol.onLake,
          icon: const Icon(Icons.tune),
          onPressed: () => _open(SettingsScreen(settings: widget.settings, subs: subs, firebase: widget.firebase, ads: widget.ads)),
        ),
      ]),
    );

    final hero = LakeStage(
      child: SafeArea(
        bottom: false,
        child: Column(children: [
          bar,
          Expanded(
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 16),
              child: Center(
                child: TwoScreensBleed(
                  child: TwoScreens(sun: main == null ? 0 : .62, phone: main == null ? 0 : 1, label: s['picture']),
                ),
              ),
            ),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(24, 0, 24, 28),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 560),
              child: AnimatedOpacity(
                opacity: pcs == null ? 0 : 1,
                duration: const Duration(milliseconds: 250),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Row(children: [
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(main?.name ?? s['home.empty.title'],
                            maxLines: 2,
                            overflow: TextOverflow.ellipsis,
                            style: t.headlineSmall!.copyWith(color: Sol.onLake)),
                        const SizedBox(height: 4),
                        Text(main == null ? s['home.empty.body'] : s['home.ready'],
                            style: t.bodyLarge!.copyWith(color: Sol.onLakeQuiet)),
                      ]),
                    ),
                    if (main != null) _menu(main, first: true, color: Sol.onLake),
                  ]),
                  const SizedBox(height: 20),
                  FilledButton(
                    key: Key(main == null ? 'add' : 'connect'),
                    onPressed: pcs == null ? null : (main == null ? _add : () => _connect(main)),
                    child: Text(main == null ? s['home.add'] : s['home.connect']),
                  ),
                ]),
              ),
            ),
          ),
        ]),
      ),
    );
    final banner = subs == null ? null : SolBannerSlot(subs: subs);
    if (main == null) {
      return Scaffold(
        backgroundColor: Sol.lake,
        body: hero,
        bottomNavigationBar: banner,
      );
    }

    final others = Column560(
      padding: const EdgeInsets.fromLTRB(12, 16, 12, 24),
      children: [
        if (pcs!.length > 1)
          Padding(
            padding: const EdgeInsets.fromLTRB(12, 4, 12, 4),
            child: Text(s['home.others'], style: t.titleLarge),
          ),
        for (final pc in pcs.skip(1))
          _Line(
            key: Key('pc-${pc.fingerprint}'),
            icon: Icons.desktop_windows_outlined,
            title: pc.name,
            detail: pc.host,
            onTap: () => _connect(pc),
            trailing: _menu(pc, first: false),
          ),
        _Line(key: const Key('add'), icon: Icons.add, title: s['home.addAnother'], onTap: _add),
      ],
    );
    return Scaffold(
      bottomNavigationBar: banner,
      body: LayoutBuilder(builder: (context, box) {
        if (box.maxWidth >= 720) {
          return Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Expanded(child: hero),
            SizedBox(width: box.maxWidth > 1000 ? 380 : 320, child: SafeArea(bottom: false, child: others)),
          ]);
        }
        final list = pcs.length > 1 ? 210.0 : 104.0;
        return Column(children: [
          Expanded(child: hero),
          SizedBox(height: list + MediaQuery.paddingOf(context).bottom, child: others),
        ]);
      }),
    );
  }
}

class _Line extends StatelessWidget {
  const _Line({super.key, required this.icon, required this.title, this.detail, required this.onTap, this.trailing});
  final IconData icon;
  final String title;
  final String? detail;
  final VoidCallback onTap;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return InkWell(
      borderRadius: BorderRadius.circular(16),
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsetsDirectional.fromSTEB(12, 8, 4, 8),
        child: Row(children: [
          Container(
            width: 44,
            height: 44,
            decoration: BoxDecoration(
                color: theme.colorScheme.surfaceContainer, borderRadius: BorderRadius.circular(13)),
            child: Icon(icon, size: 22, color: theme.colorScheme.primary),
          ),
          const SizedBox(width: 14),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(title, maxLines: 1, overflow: TextOverflow.ellipsis, style: theme.textTheme.titleMedium),
              if (detail != null)
                Text(detail!,
                    style: theme.textTheme.bodyMedium!.copyWith(color: theme.colorScheme.onSurfaceVariant)),
            ]),
          ),
          ?trailing,
        ]),
      ),
    );
  }
}
