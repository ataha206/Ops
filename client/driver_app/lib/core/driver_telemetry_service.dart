import 'dart:async';
import 'dart:ui';

import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart' show debugPrint, kDebugMode, kIsWeb;
import 'package:flutter_background_service/flutter_background_service.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';
import 'package:geolocator/geolocator.dart';

import 'telemetry_prefs.dart';

/// Interval for sampling GPS and POSTing to [POST telemetry].
const driverTelemetryInterval = Duration(seconds: 10);

const _notificationChannelId = 'fleet_telemetry_v1';
const _notificationId = 888;

Future<void> configureDriverTelemetryService() async {
  if (kIsWeb) {
    return;
  }

  final notif = FlutterLocalNotificationsPlugin();

  const androidInit = AndroidInitializationSettings('@mipmap/ic_launcher');
  const iosInit = DarwinInitializationSettings();
  await notif.initialize(
    const InitializationSettings(android: androidInit, iOS: iosInit),
  );

  const ch = AndroidNotificationChannel(
    _notificationChannelId,
    'Fleet telemetry',
    description: 'Person and/or vehicle GPS in background',
    importance: Importance.low,
  );
  await notif
      .resolvePlatformSpecificImplementation<
          AndroidFlutterLocalNotificationsPlugin>()
      ?.createNotificationChannel(ch);

  final service = FlutterBackgroundService();
  await service.configure(
    androidConfiguration: AndroidConfiguration(
      onStart: driverTelemetryOnStart,
      autoStart: false,
      isForegroundMode: true,
      notificationChannelId: _notificationChannelId,
      initialNotificationTitle: 'Fleet GPS',
      initialNotificationContent:
          'Sending GPS every ${driverTelemetryInterval.inSeconds} s (person and/or vehicle)',
      foregroundServiceNotificationId: _notificationId,
    ),
    iosConfiguration: IosConfiguration(
      autoStart: false,
      onForeground: driverTelemetryOnStart,
      onBackground: driverTelemetryOnIosBackground,
    ),
  );
}

@pragma('vm:entry-point')
Future<bool> driverTelemetryOnIosBackground(ServiceInstance service) async {
  DartPluginRegistrant.ensureInitialized();
  return true;
}

@pragma('vm:entry-point')
void driverTelemetryOnStart(ServiceInstance service) async {
  DartPluginRegistrant.ensureInitialized();

  Timer? timer;

  service.on('stop').listen((_) async {
    timer?.cancel();
    await service.stopSelf();
  });

  timer = Timer.periodic(driverTelemetryInterval, (_) async {
    await _telemetryTick(service);
  });
}

Future<void> _telemetryTick(ServiceInstance service) async {
  final cfg = await TelemetryPrefs.read();
  final baseUrl = cfg.baseUrl;
  final token = cfg.token;
  final vehicleId = cfg.vehicleId;
  final personId = cfg.personId;
  if (baseUrl == null ||
      baseUrl.isEmpty ||
      token == null ||
      token.isEmpty ||
      ((vehicleId == null || vehicleId.isEmpty) &&
          (personId == null || personId.isEmpty))) {
    return;
  }

  if (!await Geolocator.isLocationServiceEnabled()) {
    return;
  }

  Position? pos;
  try {
    pos = await Geolocator.getCurrentPosition(
      locationSettings: const LocationSettings(
        accuracy: LocationAccuracy.high,
        timeLimit: Duration(seconds: 12),
      ),
    );
  } catch (_) {
    return;
  }

  final dio = Dio(
    BaseOptions(
      baseUrl: baseUrl,
      connectTimeout: const Duration(seconds: 15),
      receiveTimeout: const Duration(seconds: 20),
      headers: {'Accept': 'application/json'},
    ),
  );
  dio.options.headers['Authorization'] = 'Bearer $token';

  final speedKph =
      pos.speed >= 0.2 ? (pos.speed * 3.6).round() : null;
  final heading = pos.heading >= 0 && pos.heading <= 360
      ? pos.heading
      : null;

  final points = <dynamic>[
    <String, dynamic>{
      'recordedAtUtc': DateTime.now().toUtc().toIso8601String(),
      'latitude': pos.latitude,
      'longitude': pos.longitude,
      if (speedKph != null) 'speedKph': speedKph,
      if (heading != null) 'headingDegrees': heading,
    },
  ];

  Future<void> postTelemetry(Map<String, dynamic> data) async {
    try {
      await dio.post<dynamic>('/api/tenant/driver/telemetry', data: data);
    } on DioException catch (e) {
      if (kDebugMode) {
        debugPrint(
          'Fleet telemetry POST failed: ${e.response?.statusCode} ${e.response?.data}',
        );
      }
    } catch (e) {
      if (kDebugMode) {
        debugPrint('Fleet telemetry POST failed: $e');
      }
    }
  }

  // Person pin on the live map uses Person.LastLatitude — API only updates it
  // when vehicleId is omitted. If we only send vehicleId, JWT person_id is ignored.
  if (personId != null && personId.isNotEmpty) {
    await postTelemetry(<String, dynamic>{'points': points});
  }
  if (vehicleId != null && vehicleId.isNotEmpty) {
    await postTelemetry(<String, dynamic>{'vehicleId': vehicleId, 'points': points});
  }

  if (service is AndroidServiceInstance) {
    if (await service.isForegroundService()) {
      service.setForegroundNotificationInfo(
        title: 'Fleet GPS',
        content: 'Last sent: ${DateTime.now().toUtc().toIso8601String()} UTC',
      );
    }
  }
}

class DriverTelemetryService {
  static Future<void> start() async {
    if (kIsWeb) {
      return;
    }
    final s = FlutterBackgroundService();
    if (await s.isRunning()) {
      return;
    }
    await s.startService();
  }

  static Future<void> stop() async {
    if (kIsWeb) {
      return;
    }
    final s = FlutterBackgroundService();
    if (await s.isRunning()) {
      s.invoke('stop');
    }
  }
}
