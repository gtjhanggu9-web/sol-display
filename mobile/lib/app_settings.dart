import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import 'strings.dart';

enum ThemeChoice { system, light, dark }

enum PointerMode { touch, trackpad }

enum Quality {
  smooth(5000000),
  balanced(12000000),
  sharp(25000000);

  const Quality(this.bitrate);
  final int bitrate;
}

/// Preferences that survive restarts. Holds nothing secret.
class AppSettings extends ChangeNotifier {
  AppSettings([this._storage = const FlutterSecureStorage()]);
  final FlutterSecureStorage _storage;

  ThemeChoice theme = ThemeChoice.system;
  PointerMode pointer = PointerMode.touch;
  Quality quality = Quality.balanced;
  bool fill = false, showStats = true, welcomed = false;

  /// Null follows the phone.
  String? language;

  Strings get strings {
    if (language != null) return Strings.of(language!);
    final loc = PlatformDispatcher.instance.locale;
    if (loc.languageCode == 'zh') {
      final isTrad = loc.scriptCode == 'Hant' || const {'TW', 'HK', 'MO'}.contains(loc.countryCode);
      return Strings.of(isTrad ? 'zh_TW' : 'zh_CN');
    }
    return Strings.of(loc.languageCode);
  }

  Future<void> load() async {
    try {
      final raw = await _storage.read(key: 'settings');
      if (raw == null) return;
      final j = jsonDecode(raw) as Map<String, dynamic>;
      T pick<T extends Enum>(List<T> all, String key, T fallback) =>
          all.firstWhere((e) => e.name == j[key], orElse: () => fallback);
      theme = pick(ThemeChoice.values, 'theme', theme);
      pointer = pick(PointerMode.values, 'pointer', pointer);
      quality = pick(Quality.values, 'quality', quality);
      fill = j['fill'] == true;
      showStats = j['stats'] != false;
      welcomed = j['welcomed'] == true;
      language = j['language'] as String?;
    } catch (_) {
      // Damaged preferences must never stop the app from opening; defaults are used.
    }
    notifyListeners();
  }

  Future<void> update(void Function(AppSettings s) change) async {
    change(this);
    notifyListeners();
    await _storage.write(
        key: 'settings',
        value: jsonEncode({
          'theme': theme.name,
          'pointer': pointer.name,
          'quality': quality.name,
          'fill': fill,
          'stats': showStats,
          'welcomed': welcomed,
          'language': language,
        }));
  }
}
