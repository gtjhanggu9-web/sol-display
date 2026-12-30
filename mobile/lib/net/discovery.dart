import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:math';
import 'dart:typed_data';

/// A PC that answered on the local network. Not trusted: pairing still checks its identity.
class FoundPc {
  const FoundPc(this.name, this.host, this.port);
  final String name, host;
  final int port;
}

const int discoveryPort = 47821;
const _magic = 'SOLD1?';

/// Asks the local network for PCs running Sol Display for [duration].
Stream<FoundPc> findPcs({
  Duration duration = const Duration(seconds: 6),
  int port = discoveryPort,
  List<InternetAddress>? targets,
}) {
  final out = StreamController<FoundPc>();
  RawDatagramSocket? socket;
  Timer? repeat, end;

  Future<void> stop() async {
    repeat?.cancel();
    end?.cancel();
    socket?.close();
    if (!out.isClosed) await out.close();
  }

  Future<void> start() async {
    try {
      final s = await RawDatagramSocket.bind(InternetAddress.anyIPv4, 0);
      socket = s;
      if (out.isClosed) return s.close();
      s.broadcastEnabled = true;
      final random = Random.secure();
      final nonce = List.generate(16, (_) => random.nextInt(256));
      // Padded so that an answer is never larger than the question (no traffic amplification).
      final ask = Uint8List(256)
        ..setAll(0, ascii.encode(_magic))
        ..setAll(_magic.length, nonce);
      final expected = base64Encode(nonce);
      final seen = <String>{};
      s.listen((event) {
        if (event != RawSocketEvent.read) return;
        final d = s.receive();
        if (d == null || d.data.length > 256) return;
        try {
          final j = jsonDecode(utf8.decode(d.data)) as Map<String, dynamic>;
          final name = j['name'] as String, p = j['port'] as int;
          if (j['n'] != expected || p < 1 || p > 65535 || name.isEmpty || name.length > 64) return;
          if (seen.add('${d.address.address}:$p')) out.add(FoundPc(name, d.address.address, p));
        } catch (_) {
          // Unrelated or malformed traffic on this port is ignored.
        }
      }, onError: (Object _) {});

      final to = targets ?? await _broadcastAddresses();
      void send() {
        for (final a in to) {
          try {
            s.send(ask, a, port);
          } on SocketException {
            // This network refuses broadcasts; another one may still answer.
          }
        }
      }

      send();
      repeat = Timer.periodic(const Duration(seconds: 1), (_) => send());
      end = Timer(duration, stop);
    } on SocketException {
      await stop();
    }
  }

  out
    ..onListen = start
    ..onCancel = stop;
  return out.stream;
}

Future<List<InternetAddress>> _broadcastAddresses() async {
  final all = {'255.255.255.255'};
  for (final i in await NetworkInterface.list(type: InternetAddressType.IPv4)) {
    for (final a in i.addresses) {
      final b = a.rawAddress;
      all.add('${b[0]}.${b[1]}.${b[2]}.255');
    }
  }
  return [for (final a in all) InternetAddress(a)];
}
