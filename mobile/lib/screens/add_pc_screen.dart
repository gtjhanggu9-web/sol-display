import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../app_settings.dart';
import '../design/parts.dart';
import '../net/discovery.dart';
import '../net/pc_store.dart';
import '../services/subscription_service.dart';
import 'link_screen.dart';
import 'qr_scan_screen.dart';

/// Parses "host" or "host:port" as the PC program shows it.
(String, int)? parseAddress(String text) {
  final m = RegExp(r'^([A-Za-z0-9](?:[A-Za-z0-9.-]{0,251}[A-Za-z0-9])?)(?::(\d{1,5}))?$').firstMatch(text.trim());
  if (m == null) return null;
  final host = m[1]!, port = int.parse(m[2] ?? '47820');
  if (port < 1 || port > 65535) return null;
  if (RegExp(r'^[\d.]+$').hasMatch(host)) {
    final parts = host.split('.');
    if (parts.length != 4 || parts.any((p) => p.isEmpty || p.length > 3 || int.parse(p) > 255)) return null;
  }
  return (host, port);
}

class AddPcScreen extends StatefulWidget {
  const AddPcScreen({super.key, required this.settings, required this.store, this.subs, this.search = findPcs});
  final AppSettings settings;
  final PcStore store;
  final SubscriptionService? subs;
  final Stream<FoundPc> Function() search;
  @override
  State<AddPcScreen> createState() => _AddPcScreenState();
}

class _AddPcScreenState extends State<AddPcScreen> {
  final _address = TextEditingController();
  final _found = <FoundPc>[];
  StreamSubscription<FoundPc>? _search;
  bool _searching = false, _bad = false;

  @override
  void initState() {
    super.initState();
    _find();
  }

  void _find() {
    _search?.cancel();
    _found.clear();
    _searching = true;
    _search = widget.search().listen(
          (pc) => setState(() => _found.add(pc)),
          onDone: () => setState(() => _searching = false),
        );
  }

  @override
  void dispose() {
    _search?.cancel();
    _address.dispose();
    super.dispose();
  }

  void _pair(String name, String host, int port) {
    FocusScope.of(context).unfocus();
    Navigator.of(context).pushReplacement(MaterialPageRoute<void>(
        builder: (_) => LinkScreen.pair(
            settings: widget.settings, store: widget.store, name: name, host: host, port: port, subs: widget.subs)));
  }

  void _submit() {
    final a = parseAddress(_address.text);
    if (a == null) return setState(() => _bad = true);
    _pair(a.$1, a.$1, a.$2);
  }

  @override
  Widget build(BuildContext context) {
    final s = widget.settings.strings;
    final theme = Theme.of(context);
    final c = theme.colorScheme, t = theme.textTheme;
    return Scaffold(
      appBar: AppBar(backgroundColor: c.surface, scrolledUnderElevation: 0),
      body: Column560(children: [
        Text(s['add.title'], style: t.displaySmall),
        const SizedBox(height: 22),
        Material(
          color: c.surfaceContainerLow,
          borderRadius: BorderRadius.circular(18),
          clipBehavior: Clip.antiAlias,
          child: InkWell(
            key: const Key('scan-qr'),
            onTap: () => Navigator.of(context).pushReplacement(MaterialPageRoute<void>(
                builder: (_) => QrScanScreen(settings: widget.settings, store: widget.store, subs: widget.subs))),
            child: Padding(
              padding: const EdgeInsets.all(18),
              child: Row(children: [
                Container(
                  width: 46,
                  height: 46,
                  decoration: BoxDecoration(color: c.surfaceContainerHigh, borderRadius: BorderRadius.circular(13)),
                  child: Icon(Icons.qr_code_scanner, color: c.primary),
                ),
                const SizedBox(width: 16),
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(s['add.qr.title'], style: t.titleMedium),
                    Text(s['add.qr.body'], style: t.bodyMedium!.copyWith(color: c.onSurfaceVariant)),
                  ]),
                ),
                Icon(Icons.arrow_forward, size: 20, color: c.onSurfaceVariant),
              ]),
            ),
          ),
        ),
        const SizedBox(height: 28),
        Row(children: [
          Expanded(child: Text(s['add.nearby'], style: t.titleLarge)),
          if (_searching)
            Semantics(
              label: s['add.searching'],
              child: const SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2.5)),
            )
          else
            TextButton(onPressed: () => setState(_find), child: Text(s['add.again'])),
        ]),
        const SizedBox(height: 12),
        AnimatedSize(
          duration: const Duration(milliseconds: 200),
          alignment: Alignment.topCenter,
          child: Column(children: [
            if (_found.isEmpty)
              Container(
                width: double.infinity,
                padding: const EdgeInsets.all(20),
                decoration:
                    BoxDecoration(color: c.surfaceContainerLow, borderRadius: BorderRadius.circular(18)),
                child: Text(_searching ? s['add.searching'] : s['add.none'],
                    style: t.bodyLarge!.copyWith(color: c.onSurfaceVariant)),
              ),
            for (final pc in _found)
              Padding(
                padding: const EdgeInsets.only(bottom: 10),
                child: Material(
                  color: c.surfaceContainerLow,
                  borderRadius: BorderRadius.circular(18),
                  clipBehavior: Clip.antiAlias,
                  child: InkWell(
                    key: Key('found-${pc.host}'),
                    onTap: () => _pair(pc.name, pc.host, pc.port),
                    child: Padding(
                      padding: const EdgeInsets.all(18),
                      child: Row(children: [
                        Icon(Icons.desktop_windows_outlined, color: c.primary),
                        const SizedBox(width: 16),
                        Expanded(
                          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            Text(pc.name, style: t.titleMedium, maxLines: 1, overflow: TextOverflow.ellipsis),
                            Text(pc.host, style: t.bodyMedium!.copyWith(color: c.onSurfaceVariant)),
                          ]),
                        ),
                        Icon(Icons.arrow_forward, size: 20, color: c.onSurfaceVariant),
                      ]),
                    ),
                  ),
                ),
              ),
          ]),
        ),
        const SizedBox(height: 32),
        Text(s['add.address'], style: t.titleLarge),
        const SizedBox(height: 4),
        Text(s['add.address.help'], style: t.bodyLarge!.copyWith(color: c.onSurfaceVariant)),
        const SizedBox(height: 14),
        TextField(
          key: const Key('address'),
          controller: _address,
          keyboardType: TextInputType.url,
          autocorrect: false,
          enableSuggestions: false,
          textInputAction: TextInputAction.go,
          style: t.titleMedium!.copyWith(fontSize: 18),
          onChanged: (_) {
            if (_bad) setState(() => _bad = false);
          },
          onSubmitted: (_) => _submit(),
          decoration: InputDecoration(
              hintText: s['add.address.hint'], errorText: _bad ? s['add.address.bad'] : null, errorMaxLines: 3),
        ),
        const SizedBox(height: 14),
        FilledButton(key: const Key('pair'), onPressed: _submit, child: Text(s['add.connect'])),
      ]),
    );
  }
}
