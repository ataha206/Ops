import 'package:shared_preferences/shared_preferences.dart';

/// Values readable from the telemetry background isolate (not secure storage).
class TelemetryPrefs {
  static const _kBaseUrl = 'telemetry_base_url';
  static const _kToken = 'telemetry_access_token';
  static const _kVehicleId = 'telemetry_vehicle_id';
  static const _kPersonId = 'telemetry_person_id';

  static Future<void> writeAuth({
    required String baseUrl,
    required String accessToken,
    String? personId,
  }) async {
    final p = await SharedPreferences.getInstance();
    await p.setString(_kBaseUrl, baseUrl);
    await p.setString(_kToken, accessToken);
    if (personId != null && personId.isNotEmpty) {
      await p.setString(_kPersonId, personId);
    } else {
      await p.remove(_kPersonId);
    }
  }

  static Future<void> setVehicleId(String? vehicleId) async {
    final p = await SharedPreferences.getInstance();
    if (vehicleId != null && vehicleId.isNotEmpty) {
      await p.setString(_kVehicleId, vehicleId);
    } else {
      await p.remove(_kVehicleId);
    }
  }

  static Future<void> clear() async {
    final p = await SharedPreferences.getInstance();
    await p.remove(_kBaseUrl);
    await p.remove(_kToken);
    await p.remove(_kVehicleId);
    await p.remove(_kPersonId);
  }

  static Future<
          ({
            String? baseUrl,
            String? token,
            String? vehicleId,
            String? personId,
          })>
      read() async {
    final p = await SharedPreferences.getInstance();
    return (
      baseUrl: p.getString(_kBaseUrl),
      token: p.getString(_kToken),
      vehicleId: p.getString(_kVehicleId),
      personId: p.getString(_kPersonId),
    );
  }
}
