import 'dart:async';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:sol_display/net/pc_connection.dart';

/// Runs the app's own connection code against the real PC engine.
/// Start "DevHost.exe 60" on this computer first and set SOL_PC=1.
void main() {
  test('pairs, receives live video, measures delay, reconnects, refuses strangers', () async {
    Future<int> watch(PcConnection c) async {
      var frames = 0, last = 0, ordered = true;
      final size = Completer<(int, int)>(), delay = Completer<int>();
      c.onVideoSize = (w, h) {
        if (!size.isCompleted) size.complete((w, h));
      };
      c.onLatency = (ms) {
        if (!delay.isCompleted) delay.complete(ms);
      };
      c.onVideo = (f) {
        frames++;
        ordered &= f.sequence > last;
        last = f.sequence;
        c.acknowledge(f.sequence);
      };
      c.setBitrate(5000000);
      c.requestKeyFrame();
      final (w, h) = await size.future.timeout(const Duration(seconds: 5));
      expect(w >= 640 && h >= 360, isTrue);
      expect(await delay.future.timeout(const Duration(seconds: 5)), lessThan(500));
      expect(ordered, isTrue);
      expect(frames, greaterThan(0));
      return frames;
    }

    String? code;
    final (c, pc) = await PcConnection.pairWithCode(
        host: '127.0.0.1', port: 47820, deviceId: 'link-test', deviceName: 'Test', onCode: (v) => code = v);
    expect(code, matches(RegExp(r'^\d{6}$')));
    // ignore: avoid_print
    print('frames after pairing: ${await watch(c)}');
    c.close();

    final again = await PcConnection.connect(pc, 'link-test');
    // ignore: avoid_print
    print('frames after reconnecting: ${await watch(again)}');
    again.close();

    final wrongToken =
        SavedPc(name: pc.name, host: pc.host, port: pc.port, fingerprint: pc.fingerprint, token: 'A' * 43);
    await expectLater(PcConnection.connect(wrongToken, 'link-test'),
        throwsA(isA<ConnectionFailure>().having((e) => e.code, 'code', 'unauthorized')));
    final wrongPc =
        SavedPc(name: pc.name, host: pc.host, port: pc.port, fingerprint: '0' * 64, token: pc.token);
    await expectLater(PcConnection.connect(wrongPc, 'link-test'),
        throwsA(isA<ConnectionFailure>().having((e) => e.code, 'code', 'identity_changed')));
  }, skip: Platform.environment['SOL_PC'] == null, timeout: const Timeout(Duration(seconds: 60)));
}
