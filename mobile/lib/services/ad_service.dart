import 'dart:async';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:google_mobile_ads/google_mobile_ads.dart';
import 'package:material_ui/material_ui.dart';

import 'subscription_service.dart';

/// Manages AdMob App Open and Banner ads ONLY (interstitial ads are strictly forbidden).
/// Follows official AdMob SDK + UMP GDPR consent rules without custom cooldowns or caps.
/// Uses Google official test ad units in non-release builds and dart-define production IDs in release.
class AdService {
  // Official Google AdMob test unit IDs (used in debug/dev builds).
  static const _testAndroidAppOpen = 'ca-app-pub-3940256099942544/9257395921';
  static const _testIosAppOpen = 'ca-app-pub-3940256099942544/5575463023';
  static const _testAndroidBanner = 'ca-app-pub-3940256099942544/6300978111';
  static const _testIosBanner = 'ca-app-pub-3940256099942544/2934735716';

  // Production unit IDs injected at release build time via --dart-define.
  static const _prodAndroidAppOpen = String.fromEnvironment('ADMOB_ANDROID_APP_OPEN');
  static const _prodIosAppOpen = String.fromEnvironment('ADMOB_IOS_APP_OPEN');
  static const _prodAndroidBanner = String.fromEnvironment('ADMOB_ANDROID_BANNER');
  static const _prodIosBanner = String.fromEnvironment('ADMOB_IOS_BANNER');

  /// True once the consent rules allow ad requests and the SDK has started. No ad is requested before that.
  static final ready = ValueNotifier<bool>(false);

  /// True where the user must be able to change the ad consent later (Settings shows an entry).
  static final privacyOptions = ValueNotifier<bool>(false);

  AdService(this._subs);
  final SubscriptionService _subs;

  bool _initialized = false;
  AppOpenAd? _appOpen;
  bool _showingAppOpen = false;

  static String get appOpenUnitId {
    if (kReleaseMode) {
      final prod = Platform.isIOS ? _prodIosAppOpen : _prodAndroidAppOpen;
      if (prod.isNotEmpty) return prod;
    }
    return Platform.isIOS ? _testIosAppOpen : _testAndroidAppOpen;
  }

  static String get bannerUnitId {
    if (kReleaseMode) {
      final prod = Platform.isIOS ? _prodIosBanner : _prodAndroidBanner;
      if (prod.isNotEmpty) return prod;
    }
    return Platform.isIOS ? _testIosBanner : _testAndroidBanner;
  }

  Future<void> init() async {
    if (_initialized || !(Platform.isAndroid || Platform.isIOS)) return;
    try {
      await _requestUmpConsent();
      await _applyConsent();
    } catch (_) {
      ready.value = false;
    }
  }

  /// Completes after the consent form, if one is required, has been answered.
  Future<void> _requestUmpConsent() {
    final done = Completer<void>();
    void finish() {
      if (!done.isCompleted) done.complete();
    }

    ConsentInformation.instance.requestConsentInfoUpdate(
      ConsentRequestParameters(),
      () => ConsentForm.loadAndShowConsentFormIfRequired((_) => finish()).catchError((_) => finish()),
      (_) => finish(),
    );
    return done.future;
  }

  Future<void> _applyConsent() async {
    final info = ConsentInformation.instance;
    privacyOptions.value =
        await info.getPrivacyOptionsRequirementStatus() == PrivacyOptionsRequirementStatus.required;
    if (!await info.canRequestAds()) {
      ready.value = false;
      _appOpen?.dispose();
      _appOpen = null;
      return;
    }
    if (!_initialized) {
      await MobileAds.instance.initialize();
      _initialized = true;
    }
    ready.value = true;
    loadAppOpen();
  }

  Future<void> showPrivacyOptions() async {
    try {
      final done = Completer<void>();
      await ConsentForm.showPrivacyOptionsForm((_) {
        if (!done.isCompleted) done.complete();
      });
      await done.future;
      await _applyConsent();
    } catch (_) {}
  }

  void loadAppOpen() {
    if (!ready.value || _subs.isAdFree || _appOpen != null) return;
    AppOpenAd.load(
      adUnitId: appOpenUnitId,
      request: const AdRequest(),
      adLoadCallback: AppOpenAdLoadCallback(
        onAdLoaded: (ad) => _appOpen = ad,
        onAdFailedToLoad: (_) => _appOpen = null,
      ),
    );
  }

  void showAppOpenIfAvailable() {
    if (!ready.value || _subs.isAdFree || _showingAppOpen) return;
    final ad = _appOpen;
    if (ad == null) {
      loadAppOpen();
      return;
    }
    _appOpen = null;
    _showingAppOpen = true;
    ad.fullScreenContentCallback = FullScreenContentCallback(
      onAdDismissedFullScreenContent: (a) {
        a.dispose();
        _showingAppOpen = false;
        loadAppOpen();
      },
      onAdFailedToShowFullScreenContent: (a, _) {
        a.dispose();
        _showingAppOpen = false;
        loadAppOpen();
      },
    );
    ad.show();
  }

  void dispose() {
    _appOpen?.dispose();
    _appOpen = null;
  }
}

/// Adaptive bottom banner shown on permitted screens (Home, Settings) when not subscribed.
/// Never placed on DisplayScreen so the extended monitor is never obscured.
class SolBannerSlot extends StatefulWidget {
  const SolBannerSlot({super.key, required this.subs});
  final SubscriptionService subs;
  @override
  State<SolBannerSlot> createState() => _SolBannerSlotState();
}

class _SolBannerSlotState extends State<SolBannerSlot> {
  BannerAd? _banner;
  bool _loaded = false;

  @override
  void initState() {
    super.initState();
    widget.subs.addListener(_sync);
    AdService.ready.addListener(_sync);
    _sync();
  }

  void _sync() {
    if (widget.subs.isAdFree || !AdService.ready.value || !(Platform.isAndroid || Platform.isIOS)) {
      _banner?.dispose();
      _banner = null;
      if (mounted && _loaded) setState(() => _loaded = false);
      return;
    }
    if (_banner != null) return;
    try {
      final ad = BannerAd(
        size: AdSize.banner,
        adUnitId: AdService.bannerUnitId,
        request: const AdRequest(),
        listener: BannerAdListener(
          onAdLoaded: (_) {
            if (mounted) setState(() => _loaded = true);
          },
          onAdFailedToLoad: (a, _) {
            a.dispose();
            _banner = null;
          },
        ),
      );
      _banner = ad;
      ad.load();
    } catch (_) {
      _banner = null;
    }
  }

  @override
  void dispose() {
    widget.subs.removeListener(_sync);
    AdService.ready.removeListener(_sync);
    _banner?.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    if (!_loaded || _banner == null || widget.subs.isAdFree) return const SizedBox.shrink();
    return SafeArea(
      top: false,
      child: Container(
        alignment: Alignment.center,
        width: double.infinity,
        height: _banner!.size.height.toDouble(),
        child: AdWidget(ad: _banner!),
      ),
    );
  }
}
