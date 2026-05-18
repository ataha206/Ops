import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import 'config.dart';
import 'driver_telemetry_service.dart';
import 'telemetry_prefs.dart';

/// JWT + tenant context from `/api/auth/login`.
class SessionStore extends ChangeNotifier {
  static const _kToken = 'access_token';
  static const _kTenant = 'tenant_id';
  static const _kDriver = 'driver_id';
  static const _kPerson = 'person_id';
  static const _kExpires = 'expires_at';

  final _storage = const FlutterSecureStorage();
  String? _token;
  String? _tenantId;
  String? _driverId;
  String? _personId;
  bool _ready = false;

  bool get listenableReady => _ready;
  bool get hasToken => (_token ?? '').isNotEmpty;
  String? get token => _token;
  String? get tenantId => _tenantId;
  String? get driverId => _driverId;
  String? get personId => _personId;

  /// Prefer person (field app); fall back to fleet driver id for PTT peer routing etc.
  String? get fieldIdentityId =>
      (_personId != null && _personId!.isNotEmpty) ? _personId : _driverId;

  Future<void> init() async {
    _token = await _storage.read(key: _kToken);
    _tenantId = await _storage.read(key: _kTenant);
    _driverId = await _storage.read(key: _kDriver);
    _personId = await _storage.read(key: _kPerson);
    if (_token != null && _token!.isNotEmpty) {
      await TelemetryPrefs.writeAuth(
        baseUrl: ApiConfig.baseUrl,
        accessToken: _token!,
        personId: _personId,
      );
    }
    _ready = true;
    notifyListeners();
  }

  Future<void> persist({
    required String accessToken,
    required String? tenantId,
    required String? driverId,
    required String? personId,
    required String expiresAtUtc,
  }) async {
    _token = accessToken;
    _tenantId = tenantId;
    _driverId = driverId;
    _personId = personId;
    await _storage.write(key: _kToken, value: accessToken);
    if (tenantId != null && tenantId.isNotEmpty) {
      await _storage.write(key: _kTenant, value: tenantId);
    } else {
      await _storage.delete(key: _kTenant);
    }
    if (driverId != null && driverId.isNotEmpty) {
      await _storage.write(key: _kDriver, value: driverId);
    } else {
      await _storage.delete(key: _kDriver);
    }
    if (personId != null && personId.isNotEmpty) {
      await _storage.write(key: _kPerson, value: personId);
    } else {
      await _storage.delete(key: _kPerson);
    }
    await _storage.write(key: _kExpires, value: expiresAtUtc);
    await TelemetryPrefs.writeAuth(
      baseUrl: ApiConfig.baseUrl,
      accessToken: accessToken,
      personId: personId,
    );
    notifyListeners();
  }

  Future<void> clear() async {
    _token = null;
    _tenantId = null;
    _driverId = null;
    _personId = null;
    await _storage.deleteAll();
    await TelemetryPrefs.clear();
    await DriverTelemetryService.stop();
    notifyListeners();
  }
}
