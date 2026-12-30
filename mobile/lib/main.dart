import 'package:material_ui/material_ui.dart';

import 'app_settings.dart';
import 'design/theme.dart';
import 'net/pc_store.dart';
import 'screens/home_screen.dart';
import 'screens/welcome_screen.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final settings = AppSettings();
  await settings.load();
  runApp(SolDisplayApp(settings: settings, store: PcStore()));
}

class SolDisplayApp extends StatelessWidget {
  const SolDisplayApp({super.key, required this.settings, required this.store});
  final AppSettings settings;
  final PcStore store;

  @override
  Widget build(BuildContext context) => ListenableBuilder(
        listenable: settings,
        builder: (context, _) => MaterialApp(
          title: 'Sol Display',
          debugShowCheckedModeBanner: false,
          theme: Sol.theme(Brightness.light),
          darkTheme: Sol.theme(Brightness.dark),
          themeMode: switch (settings.theme) {
            ThemeChoice.system => ThemeMode.system,
            ThemeChoice.light => ThemeMode.light,
            ThemeChoice.dark => ThemeMode.dark,
          },
          home: AnimatedSwitcher(
            duration: const Duration(milliseconds: 350),
            child: settings.welcomed
                ? HomeScreen(settings: settings, store: store)
                : WelcomeScreen(settings: settings),
          ),
        ),
      );
}
