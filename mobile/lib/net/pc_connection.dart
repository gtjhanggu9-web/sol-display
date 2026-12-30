import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:math';
import 'dart:typed_data';

import 'package:crypto/crypto.dart';

const int protocolVersion = 1;

/// A failure with a stable [code] the UI can translate.
class ConnectionFailure implements Exception {
  const ConnectionFailure(this.code);
  final String code;
  @override
  String toString() => 'ConnectionFailure($code)';
}

/// What a phone keeps about an approved PC. [token] is a secret.
class SavedPc {
  const SavedPc({
    required this.name,
    required this.host,
    required this.port,
    required this.fingerprint,
    required this.token,
  });

  final String name;
  final String host;
  final int port;

  /// Lowercase hex SHA-256 of the PC certificate.
  final String fingerprint;
  final String token;

  Map<String, Object> toJson() => {
        'name': name,
        'host': host,
        'port': port,
        'fingerprint': fingerprint,
        'token': token,
      };

  static SavedPc fromJson(Map<String, dynamic> j) => SavedPc(
        name: j['name'] as String,
        host: j['host'] as String,
        port: j['port'] as int,
        fingerprint: j['fingerprint'] as String,
        token: j['token'] as String,
      );
}

class VideoFrame {
  const VideoFrame(this.sequence, this.packet);
  final int sequence;

  /// [u8 flags][i64 sequence][i64 timestampUs][H.264 Annex B]
  final Uint8List packet;
}

/// Reassembles [u32 size][u8 type][payload] messages from arbitrary chunks.
class FrameParser {
  FrameParser(this.onMessage, {this.maxPayload = 16 * 1024 * 1024});

  final void Function(int type, Uint8List payload) onMessage;
  final int maxPayload;
  final Uint8List _head = Uint8List(5);
  int _headLength = 0;
  Uint8List? _payload;
  int _filled = 0;

  void add(List<int> chunk) {
    var i = 0;
    while (i < chunk.length) {
      final payload = _payload;
      if (payload == null) {
        _head[_headLength++] = chunk[i++];
        if (_headLength < 5) continue;
        final size = ByteData.sublistView(_head).getUint32(0);
        if (size > maxPayload) throw const ConnectionFailure('protocol');
        _payload = Uint8List(size);
        _filled = 0;
        _headLength = 0;
        if (size == 0) _finish();
        continue;
      }
      final n = min(payload.length - _filled, chunk.length - i);
      payload.setRange(_filled, _filled + n, chunk, i);
      _filled += n;
      i += n;
      if (_filled == payload.length) _finish();
    }
  }

  void _finish() {
    final p = _payload!;
    _payload = null;
    onMessage(_head[4], p);
  }
}

/// Six digits both screens must show. Must match SecureServer.PairingCode on the PC.
String pairingCode(List<int> fingerprint, List<int> phoneNonce, List<int> pcNonce) {
  final h = sha256
      .convert([...utf8.encode('sol-code-v1'), ...fingerprint, ...phoneNonce, ...pcNonce]).bytes;
  final n = (h[0] << 24 | h[1] << 16 | h[2] << 8 | h[3]) & 0xFFFFFFFF;
  return (n % 1000000).toString().padLeft(6, '0');
}

/// Proof of having scanned the QR code. Must match SecureServer.QrProof on the PC.
List<int> qrProof(List<int> secret, List<int> nonce, String deviceId, List<int> fingerprint) =>
    Hmac(sha256, secret).convert([
      ...utf8.encode('sol-pair-v1'),
      ...nonce,
      ...fingerprint,
      ...utf8.encode(deviceId),
    ]).bytes;

String _hex(List<int> b) => b.map((x) => x.toRadixString(16).padLeft(2, '0')).join();

List<int> _random(int n) {
  final r = Random.secure();
  return List<int>.generate(n, (_) => r.nextInt(256));
}

/// One encrypted connection to a PC.
class PcConnection {
  PcConnection._(this._socket, this.fingerprintBytes);

  final SecureSocket _socket;
  final List<int> fingerprintBytes;
  final StreamController<Map<String, dynamic>> _control = StreamController();
  late final StreamIterator<Map<String, dynamic>> _handshake;
  final Completer<void> _closed = Completer<void>();
  final Stopwatch _clock = Stopwatch()..start();
  Timer? _pingTimer;

  void Function(VideoFrame frame)? onVideo;
  void Function(int width, int height)? onVideoSize;
  void Function(List<({int w, int h, int fps})> modes)? onDisplayModes;
  void Function(int milliseconds)? onLatency;

  String pcName = '';
  bool inputAllowed = false;
  Future<void> get closed => _closed.future;

  /// Connects and, when [expectedFingerprint] is given, refuses any other PC certificate.
  static Future<PcConnection> _open(String host, int port, String? expectedFingerprint) async {
    SecureSocket socket;
    try {
      socket = await SecureSocket.connect(
        host,
        port,
        timeout: const Duration(seconds: 6),
        // The PC's certificate is self-signed: trust comes from pinning, or from
        // comparing the pairing code, never from a certificate authority.
        onBadCertificate: (c) =>
            expectedFingerprint == null || _hex(sha256.convert(c.der).bytes) == expectedFingerprint,
      );
    } on HandshakeException {
      throw const ConnectionFailure('identity_changed');
    } on SocketException {
      throw const ConnectionFailure('unreachable');
    } on TimeoutException {
      throw const ConnectionFailure('unreachable');
    }
    // onBadCertificate is skipped for CA-issued certificates, so check the pin again here.
    final cert = socket.peerCertificate;
    final fp = cert == null ? null : sha256.convert(cert.der).bytes;
    if (fp == null || (expectedFingerprint != null && _hex(fp) != expectedFingerprint)) {
      socket.destroy();
      throw const ConnectionFailure('identity_changed');
    }
    socket.setOption(SocketOption.tcpNoDelay, true);
    final c = PcConnection._(socket, fp);
    c._listen();
    return c;
  }

  void _listen() {
    _handshake = StreamIterator(_control.stream);
    final parser = FrameParser(_onMessage);
    _socket.listen(
      (chunk) {
        try {
          parser.add(chunk);
        } catch (_) {
          close();
        }
      },
      onError: (Object _) => close(),
      onDone: close,
      cancelOnError: true,
    );
    _socket.done.then((_) => close(), onError: (Object _) => close());
  }

  void _onMessage(int type, Uint8List payload) {
    if (type == 3) {
      if (payload.length < 18) throw const ConnectionFailure('protocol');
      onVideo?.call(VideoFrame(ByteData.sublistView(payload).getInt64(1), payload));
      return;
    }
    if (type != 1) throw const ConnectionFailure('protocol');
    final m = jsonDecode(utf8.decode(payload)) as Map<String, dynamic>;
    switch (m['t']) {
      case 'video':
        onVideoSize?.call(m['w'] as int, m['h'] as int);
        final rawModes = m['modes'];
        if (rawModes is List) {
          final parsed = <({int w, int h, int fps})>[];
          for (final item in rawModes) {
            if (item is Map && item['w'] is int && item['h'] is int) {
              parsed.add((w: item['w'] as int, h: item['h'] as int, fps: (item['fps'] as int?) ?? 60));
            }
          }
          if (parsed.isNotEmpty) onDisplayModes?.call(parsed);
        }
      case 'pong':
        onLatency?.call(_clock.elapsedMilliseconds - (m['ts'] as int));
      default:
        _control.add(m);
    }
  }

  Future<Map<String, dynamic>> _next({Duration timeout = const Duration(seconds: 10)}) async {
    final bool ok;
    try {
      ok = await _handshake.moveNext().timeout(timeout);
    } on TimeoutException {
      close();
      throw const ConnectionFailure('timeout');
    }
    if (!ok) throw const ConnectionFailure('closed');
    final m = _handshake.current;
    if (m['t'] == 'error') {
      close();
      throw ConnectionFailure(m['code'] as String? ?? 'protocol');
    }
    return m;
  }

  void _send(int type, Map<String, Object?> message) {
    if (_closed.isCompleted) return;
    final body = utf8.encode(jsonEncode(message));
    final head = ByteData(5)
      ..setUint32(0, body.length)
      ..setUint8(4, type);
    _socket.add([...head.buffer.asUint8List(), ...body]);
  }

  Future<List<int>> _hello() async {
    final m = await _next();
    if (m['t'] != 'hello') throw const ConnectionFailure('protocol');
    if ((m['minProto'] as int) > protocolVersion) throw const ConnectionFailure('app_outdated');
    if ((m['proto'] as int) < protocolVersion) throw const ConnectionFailure('pc_outdated');
    pcName = m['name'] as String;
    return base64Decode(m['nonce'] as String);
  }

  Future<void> _ready() async {
    final m = await _next();
    if (m['t'] != 'ready') throw const ConnectionFailure('protocol');
    inputAllowed = m['input'] == true;
    _pingTimer = Timer.periodic(const Duration(seconds: 2),
        (_) => _send(1, {'t': 'ping', 'ts': _clock.elapsedMilliseconds}));
  }

  static Future<T> _guard<T>(PcConnection c, Future<T> Function() body) async {
    try {
      return await body();
    } catch (_) {
      c.close();
      rethrow;
    }
  }

  /// Connects to an already approved PC.
  static Future<PcConnection> connect(SavedPc pc, String deviceId) async {
    final c = await _open(pc.host, pc.port, pc.fingerprint);
    return _guard(c, () async {
      await c._hello();
      c._send(1, {'t': 'auth', 'id': deviceId, 'token': pc.token});
      await c._ready();
      return c;
    });
  }

  /// Pairs by address. [onCode] receives the digits the user must compare with the PC.
  static Future<(PcConnection, SavedPc)> pairWithCode({
    required String host,
    required int port,
    required String deviceId,
    required String deviceName,
    required void Function(String code) onCode,
  }) async {
    final c = await _open(host, port, null);
    return _guard(c, () async {
      await c._hello();
      final nonce = _random(32);
      c._send(1, {
        't': 'pairCode',
        'id': deviceId,
        'name': deviceName,
        'platform': Platform.operatingSystem,
        'commit': base64Encode(sha256.convert(nonce).bytes),
      });
      final reveal = await c._next();
      if (reveal['t'] != 'reveal') throw const ConnectionFailure('protocol');
      onCode(pairingCode(c.fingerprintBytes, nonce, base64Decode(reveal['nonce'] as String)));
      c._send(1, {'t': 'open', 'nonce': base64Encode(nonce)});
      return (c, await c._finishPairing(host, port));
    });
  }

  /// Pairs with a scanned QR code, which carries the PC's certificate fingerprint.
  static Future<(PcConnection, SavedPc)> pairWithQr({
    required String host,
    required int port,
    required String fingerprint,
    required List<int> secret,
    required String deviceId,
    required String deviceName,
  }) async {
    final c = await _open(host, port, fingerprint);
    return _guard(c, () async {
      final nonce = await c._hello();
      c._send(1, {
        't': 'pairQr',
        'id': deviceId,
        'name': deviceName,
        'platform': Platform.operatingSystem,
        'proof': base64Encode(qrProof(secret, nonce, deviceId, c.fingerprintBytes)),
      });
      return (c, await c._finishPairing(host, port));
    });
  }

  Future<SavedPc> _finishPairing(String host, int port) async {
    final m = await _next(timeout: const Duration(seconds: 95));
    if (m['t'] != 'paired') throw const ConnectionFailure('protocol');
    await _ready();
    return SavedPc(
      name: pcName,
      host: host,
      port: port,
      fingerprint: _hex(fingerprintBytes),
      token: m['token'] as String,
    );
  }

  void acknowledge(int sequence) => _send(1, {'t': 'ack', 'n': sequence});
  void requestKeyFrame() => _send(1, {'t': 'key'});
  void setBitrate(int bitsPerSecond) => _send(1, {'t': 'bitrate', 'v': bitsPerSecond});
  void setFps(int fps) => _send(1, {'t': 'fps', 'v': fps});
  void setTier(bool premium) => _send(1, {'t': 'tier', 'premium': premium});
  void setResolution(int w, int h, {int fps = 60}) => _send(1, {'t': 'resolution', 'w': w, 'h': h, 'fps': fps});
  void sendInput(Map<String, Object?> event) {
    if (inputAllowed) _send(2, event);
  }

  void close() {
    if (_closed.isCompleted) return;
    _closed.complete();
    _pingTimer?.cancel();
    _control.close();
    _socket.destroy();
  }
}
