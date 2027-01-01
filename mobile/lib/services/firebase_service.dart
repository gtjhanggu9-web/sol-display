import 'dart:io';

import 'package:firebase_analytics/firebase_analytics.dart';
import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_crashlytics/firebase_crashlytics.dart';
import 'package:firebase_remote_config/firebase_remote_config.dart';
import 'package:flutter/foundation.dart';
import 'package:package_info_plus/package_info_plus.dart';

class UpdateStatus {
  const UpdateStatus({
    required this.forceRequired,
    required this.latestVersion,
    required this.storeUrl,
    required this.pcDownloadUrl,
  });

  final bool forceRequired;
  final String latestVersion;
  final String storeUrl;
  final String pcDownloadUrl;
}

class PromoRemoteConfig {
  const PromoRemoteConfig({
    required this.enabled,
    required this.salt,
    required this.expectedHashHex,
    required this.iterations,
    required this.revokedBeforeUnix,
  });

  final bool enabled;
  final String salt;
  final String expectedHashHex;
  final int iterations;
  final int revokedBeforeUnix;
}

/// Manages Firebase Spark services: Remote Config force update (disabled by default),
/// remote promo code configuration (zero secrets in source/binary), Crashlytics, and Analytics.
class FirebaseService {
  static const defaultPcDownloadUrl = 'https://gtjhanggu9-web.github.io/sol-display/';
  static const defaultAndroidStoreUrl = 'https://play.google.com/store/apps/details?id=com.solstudio.sol_display';
  static const defaultIosStoreUrl = 'https://apps.apple.com/app/sol-display';

  bool _ready = false;
  FirebaseRemoteConfig? _remote;
  FirebaseAnalytics? _analytics;

  String pcDownloadUrl = defaultPcDownloadUrl;

  bool get isReady => _ready;

  Future<void> init() async {
    try {
      if (Firebase.apps.isEmpty) {
        await Firebase.initializeApp();
      }
      _ready = true;
      _analytics = FirebaseAnalytics.instance;
      if (!kDebugMode) {
        FlutterError.onError = FirebaseCrashlytics.instance.recordFlutterFatalError;
        PlatformDispatcher.instance.onError = (error, stack) {
          FirebaseCrashlytics.instance.recordError(error, stack, fatal: true);
          return true;
        };
      }
      _remote = FirebaseRemoteConfig.instance;
      await _remote!.setConfigSettings(RemoteConfigSettings(
        fetchTimeout: const Duration(seconds: 8),
        minimumFetchInterval: kDebugMode ? const Duration(minutes: 1) : const Duration(hours: 6),
      ));
      await _remote!.setDefaults(const {
        'force_update_enabled': false,
        'android_min_version': '1.0.0',
        'android_latest_version': '1.0.0',
        'android_store_url': defaultAndroidStoreUrl,
        'ios_min_version': '1.0.0',
        'ios_latest_version': '1.0.0',
        'ios_store_url': defaultIosStoreUrl,
        'pc_download_url': defaultPcDownloadUrl,
        'pc_latest_version': '1.0.0',
        // Promo code verifier parameters are populated ONLY in Firebase Console (never in code or Git).
        'promo_enabled': false,
        'promo_salt': '',
        'promo_code_hash': '',
        'promo_iterations': 100000,
        'promo_revoked_before': 0,
      });
    } catch (_) {
      _ready = false;
    }
  }

  PromoRemoteConfig promoConfig() {
    final r = _remote;
    if (!_ready || r == null) {
      return const PromoRemoteConfig(
        enabled: false,
        salt: '',
        expectedHashHex: '',
        iterations: 100000,
        revokedBeforeUnix: 0,
      );
    }
    return PromoRemoteConfig(
      enabled: r.getBool('promo_enabled'),
      salt: r.getString('promo_salt'),
      expectedHashHex: r.getString('promo_code_hash'),
      iterations: r.getInt('promo_iterations'),
      revokedBeforeUnix: r.getInt('promo_revoked_before'),
    );
  }

  Future<PromoRemoteConfig?> fetchPromoConfig() async {
    final r = _remote;
    if (!_ready || r == null) return null;
    try {
      // Someone is waiting with a code in hand, so do not answer from hours-old settings.
      final usual = r.settings;
      await r.setConfigSettings(RemoteConfigSettings(
        fetchTimeout: usual.fetchTimeout,
        minimumFetchInterval: const Duration(minutes: 1),
      ));
      try {
        await r.fetchAndActivate();
      } finally {
        await r.setConfigSettings(usual);
      }
      return promoConfig();
    } catch (_) {
      return promoConfig();
    }
  }

  Future<UpdateStatus> checkForceUpdate() async {
    final fallbackStore = Platform.isIOS ? defaultIosStoreUrl : defaultAndroidStoreUrl;
    if (!_ready || _remote == null) {
      return UpdateStatus(
        forceRequired: false,
        latestVersion: '1.0.0',
        storeUrl: fallbackStore,
        pcDownloadUrl: pcDownloadUrl,
      );
    }
    try {
      await _remote!.fetchAndActivate();
      final enabled = _remote!.getBool('force_update_enabled');
      final minVer = _remote!.getString(Platform.isIOS ? 'ios_min_version' : 'android_min_version');
      final latestVer = _remote!.getString(Platform.isIOS ? 'ios_latest_version' : 'android_latest_version');
      final storeUrl = _remote!.getString(Platform.isIOS ? 'ios_store_url' : 'android_store_url');
      final dl = _remote!.getString('pc_download_url');
      if (dl.startsWith('https://')) pcDownloadUrl = dl;
      final info = await PackageInfo.fromPlatform();
      final required = enabled && isVersionLower(info.version, minVer);
      return UpdateStatus(
        forceRequired: required,
        latestVersion: latestVer.isEmpty ? info.version : latestVer,
        storeUrl: storeUrl.startsWith('https://') ? storeUrl : fallbackStore,
        pcDownloadUrl: pcDownloadUrl,
      );
    } catch (_) {
      return UpdateStatus(
        forceRequired: false,
        latestVersion: '1.0.0',
        storeUrl: fallbackStore,
        pcDownloadUrl: pcDownloadUrl,
      );
    }
  }

  Future<void> logEvent(String name, [Map<String, Object>? params]) async {
    if (!_ready || _analytics == null) return;
    try {
      await _analytics!.logEvent(name: name, parameters: params);
    } catch (_) {}
  }

  static bool isVersionLower(String current, String minimum) {
    List<int> parse(String v) => v
        .split('+')
        .first
        .split('.')
        .map((p) => int.tryParse(p.trim()) ?? 0)
        .toList();
    final a = parse(current), b = parse(minimum);
    final len = a.length > b.length ? a.length : b.length;
    for (var i = 0; i < len; i++) {
      final av = i < a.length ? a[i] : 0;
      final bv = i < b.length ? b[i] : 0;
      if (av != bv) return av < bv;
    }
    return false;
  }
}
