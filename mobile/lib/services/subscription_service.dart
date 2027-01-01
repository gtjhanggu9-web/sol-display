import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:crypto/crypto.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:in_app_purchase/in_app_purchase.dart';
import 'package:in_app_purchase_android/in_app_purchase_android.dart';
import 'package:in_app_purchase_storekit/in_app_purchase_storekit.dart';
import 'package:in_app_purchase_storekit/store_kit_2_wrappers.dart';

import 'firebase_service.dart';

/// Entitlement status across paid subscriptions (1w / 1m / 1y) and remote Firebase promo codes.
///
/// Pricing (KRW; international via store localized tiers):
/// - 1 week:  1,900 KRW (sol_display_premium_7d)
/// - 1 month: 3,900 KRW (sol_display_premium_1m)
/// - 1 year: 35,000 KRW (sol_display_premium_1y) — ~25% discount vs 12 x 3,900 KRW
///
/// Security:
/// - No promo code or verifier hash is ever stored in source code, APK, AAB, IPA, or Git.
/// - Promo codes are verified strictly against remote Firebase Remote Config parameters
///   (promo_enabled, promo_salt, promo_code_hash, promo_revoked_before) using PBKDF2-HMAC-SHA256
///   with 100,000 iterations, persistent brute-force lockout (5 attempts / 15 min), and
///   device-bound HMAC attestation.
class SubscriptionService extends ChangeNotifier {
  static const weeklyProductId = 'sol_display_premium_7d';
  static const monthlyProductId = 'sol_display_premium_1m';
  static const yearlyProductId = 'sol_display_premium_1y';
  static const productIds = {weeklyProductId, monthlyProductId, yearlyProductId};

  static const int _maxPromoFailures = 5;
  static const Duration _lockoutDuration = Duration(minutes: 15);
  static const int _pbkdf2Iterations = 100000;

  SubscriptionService({
    FlutterSecureStorage? storage,
    this.firebase,
    bool? allowRemotePromo,
    Future<Set<String>?> Function()? activeProducts,
  })  : _storage = storage ?? const FlutterSecureStorage(),
        _activeProducts = activeProducts ?? _storeEntitlements,
        allowRemotePromo = allowRemotePromo ?? !Platform.isIOS;

  final FlutterSecureStorage _storage;
  final FirebaseService? firebase;
  final bool allowRemotePromo;
  final Future<Set<String>?> Function() _activeProducts;
  StreamSubscription<List<PurchaseDetails>>? _sub;

  bool _available = false;
  bool _subscribed = false;
  bool _promoActive = false;
  bool _busy = false;
  String? _activeProductId;
  String? _error;
  List<ProductDetails> _products = const [];
  String _installSecret = '';

  bool get isAvailable => _available;
  bool get isSubscribed => _subscribed;
  bool get isPromoActive => allowRemotePromo && _promoActive;

  /// True when the user has Premium via an active 1w/1m/1y subscription OR (on Android) an active remote promo code.
  bool get isPremium => _subscribed || isPromoActive;
  bool get isAdFree => isPremium;
  bool get isBusy => _busy;
  String? get activeProductId => _activeProductId;
  String? get error => _error;
  List<ProductDetails> get products => _products;

  // Feature gates (SolDisplay policy):
  // Free: real extended monitor (always free!), max 720p, max 30fps, Wi-Fi, discovery, QR, reconnect, basic touch.
  // Premium: 1080p and higher, up to 60fps, advanced quality, trackpad, keyboard & shortcuts, multi-device, no ads.
  int get maxHeight => isPremium ? 2160 : 720;
  int get maxWidth => isPremium ? 3840 : 1280;
  int get maxFps => isPremium ? 60 : 30;
  int get maxBitrate => isPremium ? 25000000 : 5000000;
  bool get allowTrackpad => isPremium;
  bool get allowKeyboard => isPremium;
  bool get allowAdvancedQuality => isPremium;
  bool get allowMultiDevice => isPremium;

  ProductDetails? productFor(String id) {
    for (final p in _products) {
      if (p.id == id) return p;
    }
    return null;
  }

  /// What a year saves against twelve months, in percent, from the prices this store really charges.
  /// Null while prices are unknown or when there is nothing worth naming.
  int? get yearlySaving => savingOf(productFor(monthlyProductId), productFor(yearlyProductId));

  @visibleForTesting
  static int? savingOf(ProductDetails? month, ProductDetails? year) {
    if (month == null || year == null || month.rawPrice <= 0 || month.currencyCode != year.currencyCode) return null;
    final percent = ((1 - year.rawPrice / (month.rawPrice * 12)) * 100).floor();
    return percent >= 5 ? percent : null;
  }

  /// Puts the real saving into a text written for 25%. Without one, the part in brackets goes.
  static String withSaving(String text, int? percent) => percent == null
      ? text.replaceFirst(RegExp(r'\s*[(（].*[)）]'), '')
      : text.replaceFirst('25', '$percent');

  Future<void> init() async {
    await _ensureInstallSecret();
    await _loadCachedEntitlements();
    await _revalidatePromoRemotely();

    try {
      final iap = InAppPurchase.instance;
      _available = await iap.isAvailable();
      if (!_available) return;
      _sub = iap.purchaseStream.listen(_onUpdates, onError: (Object e) {
        _busy = false;
        _error = 'store_error';
        notifyListeners();
      });
      await refreshSubscription();
      final response = await iap.queryProductDetails(productIds);
      _products = response.productDetails;
      notifyListeners();
    } catch (_) {
      _available = false;
    }
  }

  /// Product IDs the store reports as active right now, or null when it could not be asked.
  /// Both calls are silent: neither shows a sign-in prompt.
  static Future<Set<String>?> _storeEntitlements() async {
    try {
      if (Platform.isAndroid) {
        final past = await InAppPurchase.instance
            .getPlatformAddition<InAppPurchaseAndroidPlatformAddition>()
            .queryPastPurchases();
        if (past.error != null) return null;
        return {
          for (final p in past.pastPurchases)
            if (p.status == PurchaseStatus.purchased || p.status == PurchaseStatus.restored) p.productID,
        };
      }
      if (Platform.isIOS) {
        return {for (final t in await SK2Transaction.currentEntitlements()) t.productId};
      }
    } catch (_) {}
    return null;
  }

  /// Matches the cached subscription to the store, so an expired, cancelled or refunded plan ends.
  /// Without an answer from the store (offline) the cached state stays.
  Future<void> refreshSubscription() async {
    final active = await _activeProducts();
    if (active == null) return;
    final current = active.intersection(productIds);
    if (current.isEmpty) {
      if (!_subscribed) return;
      _subscribed = false;
      _activeProductId = null;
      await _safeDelete('sub_active');
      await _safeDelete('sub_sig');
    } else {
      if (_subscribed && current.contains(_activeProductId)) return;
      await _activate(current.first);
    }
    notifyListeners();
  }

  Future<void> _activate(String id) async {
    _subscribed = true;
    _activeProductId = id;
    await _safeWrite('sub_active', id);
    await _safeWrite('sub_sig', _signTag('sub:$id'));
  }

  Future<void> _ensureInstallSecret() async {
    try {
      var secret = await _storage.read(key: 'entitlement_bind');
      if (secret == null || secret.length < 32) {
        final seed = '${DateTime.now().microsecondsSinceEpoch}:${identityHashCode(this)}';
        secret = sha256.convert(utf8.encode(seed)).toString();
        await _storage.write(key: 'entitlement_bind', value: secret);
      }
      _installSecret = secret;
    } catch (_) {
      _installSecret = 'volatile-test-bind';
    }
  }

  String _signTag(String payload) =>
      Hmac(sha256, utf8.encode(_installSecret)).convert(utf8.encode('sol-ent-v1:$payload')).toString();

  Future<void> _loadCachedEntitlements() async {
    try {
      final cachedSub = await _storage.read(key: 'sub_active');
      final cachedSubSig = await _storage.read(key: 'sub_sig');
      if (cachedSub != null && productIds.contains(cachedSub) && cachedSubSig == _signTag('sub:$cachedSub')) {
        _subscribed = true;
        _activeProductId = cachedSub;
      }

      if (allowRemotePromo) {
        final promoTs = await _storage.read(key: 'promo_ts');
        final promoSig = await _storage.read(key: 'promo_sig');
        if (promoTs != null && promoSig == _signTag('promo:$promoTs')) {
          _promoActive = true;
        }
      } else {
        _promoActive = false;
      }
      notifyListeners();
    } catch (_) {}
  }

  /// Re-checks remote Firebase kill-switch and revocation timestamp on launch so a disabled
  /// promo code is revoked promptly without an app update.
  Future<void> _revalidatePromoRemotely() async {
    if (!allowRemotePromo || !_promoActive || firebase == null || !firebase!.isReady) return;
    final cfg = firebase!.promoConfig();
    if (!cfg.enabled) {
      await clearPromo();
      return;
    }
    try {
      final tsStr = await _storage.read(key: 'promo_ts');
      final activatedUnix = int.tryParse(tsStr ?? '') ?? 0;
      if (cfg.revokedBeforeUnix > 0 && activatedUnix < cfg.revokedBeforeUnix) {
        await clearPromo();
      }
    } catch (_) {}
  }

  /// Validates a user-entered promo code against remote Firebase Remote Config parameters (Android only).
  /// iOS uses Apple official Subscriptions and Offer Codes exclusively (App Store Guideline 3.1.1).
  /// Returns null on success, or an error code ('promo_disabled', 'promo_locked', 'promo_invalid', 'promo_offline').
  Future<String?> redeemPromoCode(String rawInput, {PromoRemoteConfig? overrideConfig}) async {
    _error = null;
    if (!allowRemotePromo) return 'promo_disabled';
    final normalized = rawInput.trim().toLowerCase();
    if (normalized.isEmpty || normalized.length > 64) return 'promo_invalid';

    // Persistent brute-force protection.
    final nowMs = DateTime.now().millisecondsSinceEpoch;
    final lockUntil = int.tryParse(await _safeRead('promo_lock_until') ?? '') ?? 0;
    if (nowMs < lockUntil) return 'promo_locked';

    final cfg = overrideConfig ?? await firebase?.fetchPromoConfig();
    if (cfg == null) return 'promo_offline';
    if (!cfg.enabled) return 'promo_disabled';
    // More than one code may be valid at a time, separated by commas (for example one for store review).
    final hashes = cfg.expectedHashHex.toLowerCase().split(',').map((h) => h.trim()).where((h) => h.length == 64).toList();
    if (cfg.salt.isEmpty || hashes.isEmpty) return 'promo_disabled';

    final derived = derivePromoVerifier(normalized, cfg.salt, iterations: cfg.iterations);
    if (!hashes.any((h) => constantTimeHexEquals(derived, h))) {
      final fails = (int.tryParse(await _safeRead('promo_fails') ?? '') ?? 0) + 1;
      await _safeWrite('promo_fails', '$fails');
      if (fails >= _maxPromoFailures) {
        await _safeWrite('promo_lock_until', '${nowMs + _lockoutDuration.inMilliseconds}');
        await _safeWrite('promo_fails', '0');
        return 'promo_locked';
      }
      return 'promo_invalid';
    }

    // Valid promo code: reset failure counter and persist device-bound entitlement.
    await _safeWrite('promo_fails', '0');
    await _safeWrite('promo_lock_until', '0');
    final ts = '${DateTime.now().millisecondsSinceEpoch ~/ 1000}';
    await _safeWrite('promo_ts', ts);
    await _safeWrite('promo_sig', _signTag('promo:$ts'));
    _promoActive = true;
    notifyListeners();
    return null;
  }

  Future<void> clearPromo() async {
    _promoActive = false;
    await _safeDelete('promo_ts');
    await _safeDelete('promo_sig');
    notifyListeners();
  }

  /// PBKDF2-HMAC-SHA256 verifier (default 100,000 iterations) so remote hashes resist brute-force.
  static String derivePromoVerifier(String normalizedCode, String salt, {int iterations = _pbkdf2Iterations}) {
    final hmac = Hmac(sha256, utf8.encode(normalizedCode));
    final saltBytes = utf8.encode(salt);
    final block = Uint8List(saltBytes.length + 4)
      ..setRange(0, saltBytes.length, saltBytes)
      ..[saltBytes.length + 3] = 1;
    var u = Uint8List.fromList(hmac.convert(block).bytes);
    final out = Uint8List.fromList(u);
    final rounds = iterations < 1000 ? 1000 : iterations;
    for (var i = 1; i < rounds; i++) {
      u = Uint8List.fromList(hmac.convert(u).bytes);
      for (var j = 0; j < out.length; j++) {
        out[j] ^= u[j];
      }
    }
    return out.map((b) => b.toRadixString(16).padLeft(2, '0')).join();
  }

  static bool constantTimeHexEquals(String a, String b) {
    if (a.length != b.length) return false;
    var diff = 0;
    for (var i = 0; i < a.length; i++) {
      diff |= a.codeUnitAt(i) ^ b.codeUnitAt(i);
    }
    return diff == 0;
  }

  Future<bool> buy(String productId) async {
    _error = null;
    if (!_available) {
      _error = 'store_unavailable';
      notifyListeners();
      return false;
    }
    final product = productFor(productId);
    if (product == null) {
      _error = 'product_unavailable';
      notifyListeners();
      return false;
    }
    _busy = true;
    notifyListeners();
    try {
      final param = PurchaseParam(productDetails: product);
      return await InAppPurchase.instance.buyNonConsumable(purchaseParam: param);
    } catch (_) {
      _busy = false;
      _error = 'purchase_failed';
      notifyListeners();
      return false;
    }
  }

  Future<void> presentIosOfferCodeSheet() async {
    if (!Platform.isIOS) return;
    try {
      final addition = InAppPurchase.instance
          .getPlatformAddition<InAppPurchaseStoreKitPlatformAddition>();
      await addition.presentCodeRedemptionSheet();
    } catch (_) {
      _error = 'store_error';
      notifyListeners();
    }
  }

  Future<void> restore() async {
    _error = null;
    if (!_available) {
      _error = 'store_unavailable';
      notifyListeners();
      return;
    }
    _busy = true;
    notifyListeners();
    try {
      await InAppPurchase.instance.restorePurchases();
      await refreshSubscription();
    } catch (_) {
      _error = 'restore_failed';
    }
    // The store sends nothing when there is nothing to restore, so never wait for an update here.
    _busy = false;
    notifyListeners();
  }

  Future<void> _onUpdates(List<PurchaseDetails> list) async {
    for (final p in list) {
      switch (p.status) {
        case PurchaseStatus.pending:
          _busy = true;
        case PurchaseStatus.purchased:
        case PurchaseStatus.restored:
          if (productIds.contains(p.productID)) {
            _busy = false;
            _error = null;
            await _activate(p.productID);
          }
        case PurchaseStatus.canceled:
          _busy = false;
        case PurchaseStatus.error:
          _busy = false;
          _error = 'purchase_failed';
      }
      if (p.pendingCompletePurchase) {
        try {
          await InAppPurchase.instance.completePurchase(p);
        } catch (_) {}
      }
    }
    notifyListeners();
  }

  Future<String?> _safeRead(String k) async {
    try {
      return await _storage.read(key: k);
    } catch (_) {
      return null;
    }
  }

  Future<void> _safeWrite(String k, String v) async {
    try {
      await _storage.write(key: k, value: v);
    } catch (_) {}
  }

  Future<void> _safeDelete(String k) async {
    try {
      await _storage.delete(key: k);
    } catch (_) {}
  }

  @override
  void dispose() {
    _sub?.cancel();
    super.dispose();
  }
}
