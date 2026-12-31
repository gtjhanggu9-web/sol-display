// Device-check entry point: the normal app with Premium unlocked, so 1080p, 60 fps, the trackpad
// and the keyboard can be measured before the store products exist.
// Store builds use lib/main.dart and never contain this file.
import 'package:sol_display/app_settings.dart';
import 'package:sol_display/main.dart';
import 'package:sol_display/net/pc_store.dart';
import 'package:sol_display/services/subscription_service.dart';
import 'package:material_ui/material_ui.dart';

class _PremiumForTests extends SubscriptionService {
  @override
  bool get isPremium => true;
}

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final settings = AppSettings();
  await settings.load();
  runApp(SolDisplayApp(settings: settings, store: PcStore(), subs: _PremiumForTests()));
}
