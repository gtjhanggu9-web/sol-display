import 'package:material_ui/material_ui.dart';

import 'net/pc_connection.dart';
import 'net/pc_store.dart';
import 'screens/display_screen.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  runApp(const SolDisplayApp());
}

class SolDisplayApp extends StatelessWidget {
  const SolDisplayApp({super.key});

  static ThemeData _theme(Brightness b) => ThemeData(
        colorScheme: ColorScheme.fromSeed(seedColor: const Color(0xFF4B5DFF), brightness: b),
      );

  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'Sol Display',
        debugShowCheckedModeBanner: false,
        theme: _theme(Brightness.light),
        darkTheme: _theme(Brightness.dark),
        home: const HomeScreen(),
      );
}

const _messages = {
  'unreachable': 'PC에 연결할 수 없습니다. 같은 Wi-Fi인지, PC 프로그램이 실행 중인지 확인해 주세요.',
  'identity_changed': '이전에 승인한 PC와 보안 정보가 다릅니다. PC를 삭제한 뒤 다시 페어링해 주세요.',
  'unauthorized': '연결 권한이 만료되었거나 철회되었습니다. 다시 페어링해 주세요.',
  'denied': 'PC에서 연결을 거부했습니다.',
  'busy': 'PC가 다른 기기의 승인을 기다리고 있습니다. 잠시 후 다시 시도해 주세요.',
  'timeout': '응답 시간이 지났습니다. 다시 시도해 주세요.',
  'app_outdated': '앱을 업데이트해야 연결할 수 있습니다.',
  'pc_outdated': 'PC 프로그램을 업데이트해야 연결할 수 있습니다.',
};

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});
  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  final _store = PcStore();
  final _address = TextEditingController();
  List<SavedPc> _pcs = [];
  bool _busy = false;
  String? _code, _error;

  @override
  void initState() {
    super.initState();
    _reload();
  }

  @override
  void dispose() {
    _address.dispose();
    super.dispose();
  }

  Future<void> _reload() async {
    final pcs = await _store.load();
    if (mounted) setState(() => _pcs = pcs);
  }

  Future<void> _run(Future<PcConnection> Function() connect) async {
    setState(() {
      _busy = true;
      _error = _code = null;
    });
    try {
      final c = await connect();
      if (!mounted) return c.close();
      setState(() => _busy = false);
      await Navigator.of(context)
          .push(MaterialPageRoute<void>(builder: (_) => DisplayScreen(connection: c)));
    } on ConnectionFailure catch (e) {
      _error = _messages[e.code] ?? '연결이 끊어졌습니다. 다시 시도해 주세요.';
    } finally {
      if (mounted) setState(() => _busy = false);
      _code = null;
      await _reload();
    }
  }

  void _pair() {
    final parts = _address.text.trim().split(':');
    final port = parts.length == 2 ? int.tryParse(parts[1]) : 47820;
    if (parts.first.isEmpty || parts.length > 2 || port == null || port < 1 || port > 65535) {
      setState(() => _error = 'PC 프로그램에 표시된 주소를 입력해 주세요. 예: 192.168.0.10');
      return;
    }
    FocusScope.of(context).unfocus();
    _run(() async {
      final (c, pc) = await PcConnection.pairWithCode(
        host: parts.first,
        port: port,
        deviceId: await _store.deviceId(),
        deviceName: 'Sol Display',
        onCode: (code) {
          if (mounted) setState(() => _code = code);
        },
      );
      await _store.save(pc);
      return c;
    });
  }

  @override
  Widget build(BuildContext context) {
    final t = Theme.of(context);
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 560),
            child: ListView(padding: const EdgeInsets.all(24), children: [
              Text('Sol Display', style: t.textTheme.headlineMedium),
              const SizedBox(height: 24),
              for (final pc in _pcs)
                Card(
                  child: ListTile(
                    key: Key('pc-${pc.fingerprint}'),
                    leading: const Icon(Icons.desktop_windows),
                    title: Text(pc.name),
                    subtitle: Text(pc.host),
                    onTap: _busy
                        ? null
                        : () => _run(() async => PcConnection.connect(pc, await _store.deviceId())),
                    trailing: IconButton(
                      tooltip: 'PC 삭제',
                      icon: const Icon(Icons.delete_outline),
                      onPressed: _busy ? null : () => _store.remove(pc).then((_) => _reload()),
                    ),
                  ),
                ),
              const SizedBox(height: 16),
              TextField(
                key: const Key('address'),
                controller: _address,
                enabled: !_busy,
                keyboardType: TextInputType.url,
                autocorrect: false,
                decoration:
                    const InputDecoration(labelText: 'PC 주소', border: OutlineInputBorder()),
              ),
              const SizedBox(height: 12),
              FilledButton(
                key: const Key('pair'),
                onPressed: _busy ? null : _pair,
                child: Text(_busy ? '연결 중…' : '새 PC 연결'),
              ),
              if (_code != null) ...[
                const SizedBox(height: 24),
                const Text('PC에 같은 숫자가 표시되면 PC에서 승인해 주세요.', textAlign: TextAlign.center),
                Text(_code!,
                    key: const Key('code'),
                    textAlign: TextAlign.center,
                    style: t.textTheme.displayMedium?.copyWith(letterSpacing: 8)),
              ],
              if (_error != null) ...[
                const SizedBox(height: 16),
                Text(_error!, key: const Key('error'), style: TextStyle(color: t.colorScheme.error)),
              ],
            ]),
          ),
        ),
      ),
    );
  }
}
