import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:sol_display/net/pc_connection.dart';

void main() {
  Uint8List message(int type, List<int> body) => Uint8List.fromList(
      [body.length >> 24, body.length >> 16 & 255, body.length >> 8 & 255, body.length & 255, type, ...body]);

  test('messages survive any chunking', () {
    final all = [...message(1, [1, 2, 3]), ...message(3, List.filled(300, 7)), ...message(1, [])];
    for (final size in [1, 2, 5, 7, 299, all.length]) {
      final got = <(int, int)>[];
      final p = FrameParser((t, b) => got.add((t, b.length)));
      for (var i = 0; i < all.length; i += size) {
        p.add(all.sublist(i, i + size > all.length ? all.length : i + size));
      }
      expect(got, [(1, 3), (3, 300), (1, 0)], reason: 'chunk size $size');
    }
  });

  test('oversized message is refused', () {
    final p = FrameParser((_, _) {}, maxPayload: 10);
    expect(() => p.add(message(1, List.filled(11, 0))), throwsA(isA<ConnectionFailure>()));
  });

  test('pairing code has six digits and depends on the certificate', () {
    final a = pairingCode(List.filled(32, 1), List.filled(32, 2), List.filled(32, 3));
    final b = pairingCode(List.filled(32, 9), List.filled(32, 2), List.filled(32, 3));
    expect(a, matches(RegExp(r'^\d{6}$')));
    expect(a, isNot(b));
  });
}
