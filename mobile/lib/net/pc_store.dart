import 'dart:convert';
import 'dart:math';

import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import 'pc_connection.dart';

/// Keeps approved PCs and their tokens in Android Keystore / iOS Keychain storage.
class PcStore {
  static const _storage = FlutterSecureStorage(
    iOptions: IOSOptions(accessibility: KeychainAccessibility.first_unlock_this_device),
  );
  static const _pcsKey = 'pcs';
  static const _idKey = 'device_id';

  Future<String> deviceId() async {
    final existing = await _storage.read(key: _idKey);
    if (existing != null) return existing;
    final r = Random.secure();
    final id = List.generate(16, (_) => r.nextInt(256).toRadixString(16).padLeft(2, '0')).join();
    await _storage.write(key: _idKey, value: id);
    return id;
  }

  Future<List<SavedPc>> load() async {
    final raw = await _storage.read(key: _pcsKey);
    if (raw == null) return [];
    return [
      for (final j in jsonDecode(raw) as List<dynamic>) SavedPc.fromJson(j as Map<String, dynamic>)
    ];
  }

  Future<void> save(SavedPc pc) async {
    final pcs = await load()
      ..removeWhere((p) => p.fingerprint == pc.fingerprint);
    await _write([pc, ...pcs]);
  }

  Future<void> remove(SavedPc pc) async =>
      _write(await load()..removeWhere((p) => p.fingerprint == pc.fingerprint));

  Future<void> _write(List<SavedPc> pcs) =>
      _storage.write(key: _pcsKey, value: jsonEncode([for (final p in pcs) p.toJson()]));
}
