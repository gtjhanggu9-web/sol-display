import 'package:flutter_test/flutter_test.dart';
import 'package:in_app_purchase/in_app_purchase.dart';
import 'package:sol_display/services/subscription_service.dart';
import 'package:sol_display/strings.dart';

ProductDetails plan(double price, [String currency = 'KRW']) => ProductDetails(
    id: 'p', title: 't', description: 'd', price: '$price', rawPrice: price, currencyCode: currency);

void main() {
  test('the yearly saving follows the prices the store charges', () {
    expect(SubscriptionService.savingOf(plan(3900), plan(35000)), 25);
    expect(SubscriptionService.savingOf(plan(1.99, 'USD'), plan(19.99, 'USD')), 16);
    expect(SubscriptionService.savingOf(plan(1.99, 'USD'), plan(23.88, 'USD')), isNull);
    expect(SubscriptionService.savingOf(plan(1.99, 'USD'), plan(35000)), isNull);
    expect(SubscriptionService.savingOf(null, plan(35000)), isNull);
  });

  test('every language can show another saving, or none', () {
    for (final s in Strings.tables.values) {
      for (final key in ['sub.yearly.save', 'sub.discount', 'sub.teaser']) {
        expect(SubscriptionService.withSaving(s[key]!, 16), allOf(contains('16'), isNot(contains('25'))), reason: s[key]);
      }
      expect(SubscriptionService.withSaving(s['sub.teaser']!, null), isNot(anyOf(contains('25'), contains('('), contains('（'))), reason: s['sub.teaser']);
    }
  });
}