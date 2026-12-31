import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:sol_display/net/discovery.dart';

void main() {
  test('answers without our nonce are ignored', () async {
    final fake = await RawDatagramSocket.bind(InternetAddress.loopbackIPv4, 0);
    fake.listen((e) {
      final d = e == RawSocketEvent.read ? fake.receive() : null;
      if (d != null) fake.send('{"name":"Evil","port":1,"n":"AAAA"}'.codeUnits, d.address, d.port);
    });
    addTearDown(fake.close);
    final found = await findPcs(
        duration: const Duration(milliseconds: 600), port: fake.port, targets: [InternetAddress.loopbackIPv4]).toList();
    expect(found, isEmpty);
  });

  test('the iOS sweep covers the private subnet only', () {
    final n = neighboursOf(InternetAddress('192.168.0.7')).map((a) => a.address).toList();
    expect(n.length, 253);
    expect(n, isNot(contains('192.168.0.7')));
    expect(n, containsAll(['192.168.0.1', '192.168.0.254']));
    expect(neighboursOf(InternetAddress('172.32.0.1')), isEmpty);
    expect(neighboursOf(InternetAddress('8.8.8.8')), isEmpty);
  });

  // Run "DiscoveryTest.exe serve 60" and set SOL_PC=1 to test against the real PC code.
  test('finds the real PC program once', () async {
    final found = await findPcs(duration: const Duration(seconds: 2), targets: [InternetAddress.loopbackIPv4]).toList();
    expect(found.length, 1);
    expect(found.single.port, 47820);
    expect(found.single.name, Platform.localHostname);
  }, skip: Platform.environment['SOL_PC'] == null);
}
