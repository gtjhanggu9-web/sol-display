import 'dart:io';

import 'package:material_ui/material_ui.dart';
import 'package:url_launcher/url_launcher.dart';

import '../app_settings.dart';
import '../design/parts.dart';
import '../design/theme.dart';
import '../design/two_screens.dart';
import '../services/firebase_service.dart';
import '../services/subscription_service.dart';

class SubscriptionScreen extends StatefulWidget {
  const SubscriptionScreen({super.key, required this.settings, required this.subs});
  final AppSettings settings;
  final SubscriptionService subs;

  @override
  State<SubscriptionScreen> createState() => _SubscriptionScreenState();
}

class _SubscriptionScreenState extends State<SubscriptionScreen> {
  final _promoCtrl = TextEditingController();
  bool _promoBusy = false;
  String? _promoMsg;
  bool _promoOk = false;

  @override
  void dispose() {
    _promoCtrl.dispose();
    super.dispose();
  }

  Future<void> _redeem() async {
    setState(() {
      _promoBusy = true;
      _promoMsg = null;
      _promoOk = false;
    });
    final err = await widget.subs.redeemPromoCode(_promoCtrl.text);
    if (!mounted) return;
    final s = widget.settings.strings;
    setState(() {
      _promoBusy = false;
      if (err == null) {
        _promoOk = true;
        _promoMsg = s['promo.applied'];
        _promoCtrl.clear();
      } else {
        _promoOk = false;
        _promoMsg = s['promo.err.$err'];
      }
    });
  }

  Future<void> _openUrl(String url) async {
    await launchUrl(Uri.parse(url), mode: LaunchMode.externalApplication);
  }

  @override
  Widget build(BuildContext context) => ListenableBuilder(
        listenable: Listenable.merge([widget.settings, widget.subs]),
        builder: (context, _) {
          final s = widget.settings.strings;
          final subs = widget.subs;
          final t = Theme.of(context).textTheme;

          final weeklyPrice = subs.productFor(SubscriptionService.weeklyProductId)?.price ?? '₩1,900';
          final monthlyPrice = subs.productFor(SubscriptionService.monthlyProductId)?.price ?? '₩3,900';
          final yearlyPrice = subs.productFor(SubscriptionService.yearlyProductId)?.price ?? '₩35,000';
          final saving = subs.yearlySaving;
          final manageUrl = Platform.isIOS
              ? 'https://apps.apple.com/account/subscriptions'
              : 'https://play.google.com/store/account/subscriptions';

          final rows = <(String, String, String)>[
            (s['cmp.extend'], s['cmp.free.ok'], s['cmp.pro.ok']),
            (s['cmp.res'], '720p · 30fps', '1080p · 60fps'),
            (s['cmp.quality'], s['quality.smooth'], s['cmp.pro.quality']),
            (s['cmp.touch'], s['live.touch'], s['cmp.pro.input']),
            (s['cmp.multi'], s['cmp.free.one'], s['cmp.pro.multi']),
            (s['cmp.ads'], s['cmp.free.ads'], s['cmp.pro.noads']),
          ];

          return Scaffold(
            backgroundColor: Sol.lakeDeep,
            appBar: AppBar(
              backgroundColor: Colors.transparent,
              foregroundColor: Sol.onLake,
              scrolledUnderElevation: 0,
            ),
            body: LakeStage(
              child: Column560(
                padding: const EdgeInsets.fromLTRB(24, 4, 24, 36),
                children: [
                  Align(alignment: AlignmentDirectional.centerStart, child: const SolMark(size: 46)),
                  const SizedBox(height: 16),
                  Text(s['sub.title'], style: t.displaySmall!.copyWith(color: Sol.onLake)),
                  const SizedBox(height: 8),
                  Text(s['sub.body'], style: t.bodyLarge!.copyWith(color: Sol.onLakeQuiet)),
                  const SizedBox(height: 20),

                  // Current plan status card
                  Container(
                    padding: const EdgeInsets.all(18),
                    decoration: BoxDecoration(
                      color: subs.isPremium ? const Color(0x2E6FD3B0) : const Color(0x26FFFFFF),
                      borderRadius: BorderRadius.circular(18),
                      border: Border.all(color: subs.isPremium ? const Color(0xFF6FD3B0) : const Color(0x33A9C8CE)),
                    ),
                    child: Row(children: [
                      Icon(
                        subs.isPremium ? Icons.verified : Icons.monitor_outlined,
                        color: subs.isPremium ? const Color(0xFF6FD3B0) : Sol.sun,
                        size: 26,
                      ),
                      const SizedBox(width: 14),
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(
                            subs.isPromoActive
                                ? s['sub.status.promo']
                                : (subs.isSubscribed ? s['sub.status.pro'] : s['sub.status.free']),
                            style: t.titleMedium!.copyWith(color: Sol.onLake),
                          ),
                          const SizedBox(height: 2),
                          Text(
                            subs.isPremium ? s['sub.active'] : s['sub.free.limits'],
                            style: t.bodyMedium!.copyWith(color: Sol.onLakeQuiet),
                          ),
                        ]),
                      ),
                    ]),
                  ),
                  const SizedBox(height: 22),

                  // Free vs Premium comparison table
                  Container(
                    decoration: BoxDecoration(
                      color: const Color(0xCC07262F),
                      borderRadius: BorderRadius.circular(18),
                      border: Border.all(color: const Color(0x33A9C8CE)),
                    ),
                    child: Column(children: [
                      Padding(
                        padding: const EdgeInsets.fromLTRB(16, 14, 16, 10),
                        child: Row(children: [
                          Expanded(flex: 5, child: Text(s['cmp.feature'], style: t.bodyMedium!.copyWith(color: Sol.onLakeQuiet, fontWeight: FontWeight.w700))),
                          Expanded(flex: 3, child: Text(s['cmp.free'], textAlign: TextAlign.center, style: t.bodyMedium!.copyWith(color: Sol.onLakeQuiet, fontWeight: FontWeight.w700))),
                          Expanded(flex: 4, child: Text(s['cmp.premium'], textAlign: TextAlign.center, style: t.bodyMedium!.copyWith(color: Sol.sun, fontWeight: FontWeight.w700))),
                        ]),
                      ),
                      const Divider(height: 1, color: Color(0x28A9C8CE)),
                      for (final (feat, freeVal, proVal) in rows) ...[
                        Padding(
                          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 11),
                          child: Row(children: [
                            Expanded(flex: 5, child: Text(feat, style: t.bodyMedium!.copyWith(color: Sol.onLake))),
                            Expanded(flex: 3, child: Text(freeVal, textAlign: TextAlign.center, style: t.bodyMedium!.copyWith(color: Sol.onLakeQuiet, fontSize: 12))),
                            Expanded(flex: 4, child: Text(proVal, textAlign: TextAlign.center, style: t.bodyMedium!.copyWith(color: Sol.onLake, fontWeight: FontWeight.w600, fontSize: 12))),
                          ]),
                        ),
                        const Divider(height: 1, color: Color(0x18A9C8CE)),
                      ],
                    ]),
                  ),
                  const SizedBox(height: 22),

                  // 3 Unified Plans (1y, 1m, 1w)
                  if (!subs.isPremium) ...[
                    _PlanCard(
                      key: const Key('plan-yearly'),
                      title: s['sub.yearly'],
                      subtitle: saving == null ? null : SubscriptionService.withSaving(s['sub.yearly.save'], saving),
                      price: yearlyPrice,
                      badge: saving == null ? null : SubscriptionService.withSaving(s['sub.discount'], saving),
                      highlighted: true,
                      busy: subs.isBusy,
                      onTap: () => subs.buy(SubscriptionService.yearlyProductId),
                    ),
                    const SizedBox(height: 10),
                    _PlanCard(
                      key: const Key('plan-monthly'),
                      title: s['sub.monthly'],
                      price: monthlyPrice,
                      highlighted: false,
                      busy: subs.isBusy,
                      onTap: () => subs.buy(SubscriptionService.monthlyProductId),
                    ),
                    const SizedBox(height: 10),
                    _PlanCard(
                      key: const Key('plan-weekly'),
                      title: s['sub.weekly'],
                      price: weeklyPrice,
                      highlighted: false,
                      busy: subs.isBusy,
                      onTap: () => subs.buy(SubscriptionService.weeklyProductId),
                    ),
                  ],

                  if (subs.error != null) ...[
                    const SizedBox(height: 14),
                    Text(
                      s['sub.err'],
                      style: t.bodyMedium!.copyWith(color: const Color(0xFFFF9C8A)),
                      textAlign: TextAlign.center,
                    ),
                  ],

                  // Android-only remote promo code card (zero hardcoded codes; verified via Firebase Remote Config).
                  // On iOS, custom promo unlock is removed in favor of official Apple Subscriptions & Offer Codes.
                  if (subs.allowRemotePromo) ...[
                    const SizedBox(height: 22),
                    Container(
                      padding: const EdgeInsets.all(18),
                      decoration: BoxDecoration(
                        color: const Color(0xCC07262F),
                        borderRadius: BorderRadius.circular(18),
                        border: Border.all(color: const Color(0x33A9C8CE)),
                      ),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                        Text(s['promo.title'], style: t.titleMedium!.copyWith(color: Sol.onLake)),
                        const SizedBox(height: 6),
                        Text(s['promo.body'], style: t.bodyMedium!.copyWith(color: Sol.onLakeQuiet, fontSize: 13)),
                        const SizedBox(height: 12),
                        if (subs.isPromoActive)
                          OutlinedButton(
                            onPressed: subs.clearPromo,
                            style: OutlinedButton.styleFrom(
                              foregroundColor: Sol.onLake,
                              side: const BorderSide(color: Color(0x55A9C8CE)),
                            ),
                            child: Text(s['promo.clear']),
                          )
                        else
                          Row(children: [
                            Expanded(
                              child: TextField(
                                key: const Key('promo-input'),
                                controller: _promoCtrl,
                                autocorrect: false,
                                enableSuggestions: false,
                                style: const TextStyle(color: Sol.onLake),
                                decoration: InputDecoration(
                                  isDense: true,
                                  hintText: s['promo.hint'],
                                  hintStyle: const TextStyle(color: Sol.onLakeQuiet),
                                  fillColor: Sol.lake,
                                  contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 13),
                                ),
                                onSubmitted: (_) => _promoBusy ? null : _redeem(),
                              ),
                            ),
                            const SizedBox(width: 10),
                            FilledButton(
                              key: const Key('promo-apply'),
                              onPressed: _promoBusy ? null : _redeem,
                              style: FilledButton.styleFrom(minimumSize: const Size(84, 48), padding: const EdgeInsets.symmetric(horizontal: 16)),
                              child: _promoBusy
                                  ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2, color: Sol.onSun))
                                  : Text(s['promo.apply']),
                            ),
                          ]),
                        if (_promoMsg != null) ...[
                          const SizedBox(height: 10),
                          Text(
                            _promoMsg!,
                            style: t.bodyMedium!.copyWith(color: _promoOk ? const Color(0xFF6FD3B0) : const Color(0xFFFF9C8A), fontSize: 13),
                          ),
                        ],
                      ]),
                    ),
                  ],

                  const SizedBox(height: 16),
                  Wrap(
                    alignment: WrapAlignment.center,
                    spacing: 8,
                    children: [
                      if (Platform.isIOS)
                        TextButton(
                          key: const Key('ios-offer-code'),
                          onPressed: subs.isBusy ? null : subs.presentIosOfferCodeSheet,
                          style: TextButton.styleFrom(foregroundColor: Sol.sun),
                          child: Text(s['promo.title']),
                        ),
                      TextButton(
                        onPressed: subs.isBusy ? null : subs.restore,
                        style: TextButton.styleFrom(foregroundColor: Sol.onLake),
                        child: Text(s['sub.restore']),
                      ),
                      TextButton(
                        onPressed: () => _openUrl(manageUrl),
                        style: TextButton.styleFrom(foregroundColor: Sol.onLakeQuiet),
                        child: Text(s['sub.manage']),
                      ),
                    ],
                  ),
                  Wrap(
                    alignment: WrapAlignment.center,
                    spacing: 12,
                    children: [
                      TextButton(
                        onPressed: () => _openUrl('${FirebaseService.defaultPcDownloadUrl}terms.html'),
                        style: TextButton.styleFrom(foregroundColor: Sol.onLakeQuiet),
                        child: Text(s['legal.terms']),
                      ),
                      TextButton(
                        onPressed: () => _openUrl('${FirebaseService.defaultPcDownloadUrl}privacy.html'),
                        style: TextButton.styleFrom(foregroundColor: Sol.onLakeQuiet),
                        child: Text(s['legal.privacy']),
                      ),
                    ],
                  ),
                  const SizedBox(height: 4),
                  Text(
                    s['sub.legal'],
                    textAlign: TextAlign.center,
                    style: t.bodyMedium!.copyWith(color: Sol.onLakeQuiet, fontSize: 12),
                  ),
                ],
              ),
            ),
          );
        },
      );
}

class _PlanCard extends StatelessWidget {
  const _PlanCard({
    super.key,
    required this.title,
    this.subtitle,
    required this.price,
    this.badge,
    required this.highlighted,
    required this.busy,
    required this.onTap,
  });

  final String title;
  final String? subtitle;
  final String price;
  final String? badge;
  final bool highlighted;
  final bool busy;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final t = Theme.of(context).textTheme;
    return Material(
      color: highlighted ? const Color(0xFF165669) : const Color(0xFF0E3440),
      borderRadius: BorderRadius.circular(18),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: busy ? null : onTap,
        child: Container(
          padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 18),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(18),
            border: Border.all(
              color: highlighted ? Sol.sun : const Color(0x44A9C8CE),
              width: highlighted ? 2 : 1,
            ),
          ),
          child: Row(children: [
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                if (badge != null)
                  Container(
                    margin: const EdgeInsets.only(bottom: 6),
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 3),
                    decoration: BoxDecoration(color: Sol.sun, borderRadius: BorderRadius.circular(999)),
                    child: Text(badge!, style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: Sol.onSun)),
                  ),
                Text(title, style: t.titleLarge!.copyWith(color: Sol.onLake)),
                if (subtitle != null)
                  Padding(
                    padding: const EdgeInsets.only(top: 2),
                    child: Text(subtitle!, style: t.bodyMedium!.copyWith(color: Sol.onLakeQuiet, fontSize: 12)),
                  ),
              ]),
            ),
            Text(price, style: t.headlineSmall!.copyWith(color: Sol.sun)),
          ]),
        ),
      ),
    );
  }
}
