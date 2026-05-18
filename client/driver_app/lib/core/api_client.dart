import 'package:dio/dio.dart';

import 'config.dart';
import 'session_store.dart';

class ApiClient {
  ApiClient({required this.session})
      : dio = Dio(
          BaseOptions(
            baseUrl: ApiConfig.baseUrl,
            connectTimeout: const Duration(seconds: 20),
            receiveTimeout: const Duration(seconds: 30),
            headers: {'Accept': 'application/json'},
          ),
        ) {
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) {
          final t = session.token;
          if (t != null && t.isNotEmpty) {
            options.headers['Authorization'] = 'Bearer $t';
          }
          handler.next(options);
        },
        onError: (e, handler) async {
          if (e.response?.statusCode == 401) {
            await session.clear();
          }
          handler.next(e);
        },
      ),
    );
  }

  final SessionStore session;
  final Dio dio;

  Future<LoginResponse> login(String email, String password) async {
    final res = await dio.post<Map<String, dynamic>>(
      '/api/auth/login',
      data: {'email': email, 'password': password},
    );
    final d = res.data!;
    return LoginResponse.fromJson(d);
  }

  Future<DriverMeDto> driverMe() async {
    final res = await dio.get<Map<String, dynamic>>('/api/tenant/driver/me');
    return DriverMeDto.fromJson(res.data!);
  }

  Future<List<FleetJobDto>> listJobs() async {
    final res = await dio.get<List<dynamic>>('/api/tenant/driver/jobs');
    return (res.data ?? [])
        .map((e) => FleetJobDto.fromJson(e as Map<String, dynamic>))
        .toList();
  }

  Future<DriverJobDetailDto> getDriverJobDetail(String jobId) async {
    final res = await dio.get<Map<String, dynamic>>('/api/tenant/driver/jobs/$jobId');
    return DriverJobDetailDto.fromJson(res.data!);
  }

  Future<FleetJobDto> patchDriverJobStatus({
    required String jobId,
    required int status,
    double? latitude,
    double? longitude,
  }) async {
    final res = await dio.patch<Map<String, dynamic>>(
      '/api/tenant/driver/jobs/$jobId/status',
      data: {
        'status': status,
        'latitude': latitude,
        'longitude': longitude,
        'occurredAtUtc': DateTime.now().toUtc().toIso8601String(),
      },
    );
    return FleetJobDto.fromJson(res.data!);
  }

  Future<FleetJobActivityDto> postDriverJobNote({
    required String jobId,
    required String text,
    double? latitude,
    double? longitude,
  }) async {
    final res = await dio.post<Map<String, dynamic>>(
      '/api/tenant/driver/jobs/$jobId/note',
      data: {
        'text': text,
        'latitude': latitude,
        'longitude': longitude,
        'occurredAtUtc': DateTime.now().toUtc().toIso8601String(),
      },
    );
    return FleetJobActivityDto.fromJson(res.data!);
  }

  Future<FleetJobActivityDto> postDriverJobMedia({
    required String jobId,
    required String filePath,
    required String filename,
    double? latitude,
    double? longitude,
  }) async {
    final form = FormData.fromMap({
      'latitude': latitude,
      'longitude': longitude,
      'occurredAtUtc': DateTime.now().toUtc().toIso8601String(),
      'file': await MultipartFile.fromFile(filePath, filename: filename),
    });
    final res = await dio.post<Map<String, dynamic>>(
      '/api/tenant/driver/jobs/$jobId/media',
      data: form,
    );
    return FleetJobActivityDto.fromJson(res.data!);
  }

  Future<List<TripRowDto>> listDriverTrips({
    required DateTime fromUtc,
    required DateTime toUtc,
  }) async {
    final res = await dio.get<List<dynamic>>(
      '/api/tenant/driver/trips',
      queryParameters: {
        'fromUtc': fromUtc.toUtc().toIso8601String(),
        'toUtc': toUtc.toUtc().toIso8601String(),
      },
    );
    return (res.data ?? [])
        .map((e) => TripRowDto.fromJson(e as Map<String, dynamic>))
        .toList();
  }

  Future<List<IncidentDto>> listIncidents() async {
    final res = await dio.get<List<dynamic>>('/api/tenant/driver/incidents');
    return (res.data ?? [])
        .map((e) => IncidentDto.fromJson(e as Map<String, dynamic>))
        .toList();
  }

  /// Sends GPS samples for a vehicle assigned to the signed-in driver.
  Future<int> postTelemetry({
    required String vehicleId,
    required List<TelemetryPointDto> points,
  }) async {
    final res = await dio.post<dynamic>(
      '/api/tenant/driver/telemetry',
      data: {
        'vehicleId': vehicleId,
        'points': points.map((p) => p.toJson()).toList(),
      },
    );
    final data = res.data;
    if (data is int) return data;
    if (data is num) return data.toInt();
    return int.tryParse('$data') ?? 0;
  }

  Future<List<DriverListItemDto>> listTenantDrivers() async {
    final res = await dio.get<List<dynamic>>('/api/tenant/drivers');
    return (res.data ?? [])
        .map((e) => DriverListItemDto.fromJson(e as Map<String, dynamic>))
        .toList();
  }

  /// يطلب توكن LiveKit لغرفة PTT؛ اسم الغرفة يجب أن يبدأ بـ `ptt:{tenantId}:` (يُبنى في الواجهة).
  Future<LiveKitTokenResponse> requestLiveKitToken(String roomName) async {
    final res = await dio.post<Map<String, dynamic>>(
      '/api/tenant/livekit/token',
      data: {'roomName': roomName},
    );
    final d = res.data!;
    return LiveKitTokenResponse(
      serverUrl: d['serverUrl'] as String,
      accessToken: d['accessToken'] as String,
      expiresInMinutes: (d['expiresInMinutes'] as num).toInt(),
    );
  }
}

class DriverListItemDto {
  DriverListItemDto({
    required this.id,
    required this.firstName,
    required this.lastName,
  });

  final String id;
  final String firstName;
  final String lastName;

  String get displayName => '$firstName $lastName'.trim();

  factory DriverListItemDto.fromJson(Map<String, dynamic> j) =>
      DriverListItemDto(
        id: j['id'].toString(),
        firstName: j['firstName'] as String? ?? '',
        lastName: j['lastName'] as String? ?? '',
      );
}

class LiveKitTokenResponse {
  LiveKitTokenResponse({
    required this.serverUrl,
    required this.accessToken,
    required this.expiresInMinutes,
  });

  final String serverUrl;
  final String accessToken;
  final int expiresInMinutes;
}

class LoginResponse {
  LoginResponse({
    required this.accessToken,
    required this.expiresAtUtc,
    required this.roles,
    required this.tenantId,
    this.driverId,
    this.personId,
    this.assignedVehicleIds,
  });

  final String accessToken;
  final DateTime expiresAtUtc;
  final List<String> roles;
  final String? tenantId;
  final String? driverId;
  final String? personId;
  final List<String>? assignedVehicleIds;

  factory LoginResponse.fromJson(Map<String, dynamic> j) => LoginResponse(
        accessToken: j['accessToken'] as String,
        expiresAtUtc: DateTime.parse(j['expiresAtUtc'] as String),
        roles: (j['roles'] as List<dynamic>).cast<String>(),
        tenantId: j['tenantId'] as String?,
        driverId: j['driverId'] as String?,
        personId: j['personId'] as String?,
        assignedVehicleIds: (j['assignedVehicleIds'] as List<dynamic>?)
            ?.map((e) => '$e')
            .toList(),
      );
}

class DriverMeDto {
  DriverMeDto({
    this.personId,
    this.driverId,
    required this.firstName,
    required this.lastName,
    required this.assignedVehicles,
  });

  final String? personId;
  final String? driverId;
  final String firstName;
  final String lastName;
  final List<DriverVehicleDto> assignedVehicles;

  factory DriverMeDto.fromJson(Map<String, dynamic> j) => DriverMeDto(
        personId: j['personId'] as String?,
        driverId: j['driverId'] as String?,
        firstName: j['firstName'] as String? ?? '',
        lastName: j['lastName'] as String? ?? '',
        assignedVehicles: ((j['assignedVehicles'] as List<dynamic>?) ?? const [])
            .map((e) => DriverVehicleDto.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}

class DriverVehicleDto {
  DriverVehicleDto({
    required this.id,
    required this.plateNumber,
    this.telematicsImei,
  });

  final String id;
  final String plateNumber;
  final String? telematicsImei;

  factory DriverVehicleDto.fromJson(Map<String, dynamic> j) =>
      DriverVehicleDto(
        id: j['id'] as String,
        plateNumber: j['plateNumber'] as String,
        telematicsImei: j['telematicsImei'] as String?,
      );
}

class TelemetryPointDto {
  TelemetryPointDto({
    required this.recordedAtUtc,
    required this.latitude,
    required this.longitude,
    this.speedKph,
    this.headingDegrees,
    this.batteryPercent,
  });

  final DateTime recordedAtUtc;
  final double latitude;
  final double longitude;
  final int? speedKph;
  final double? headingDegrees;
  final int? batteryPercent;

  Map<String, dynamic> toJson() => {
        'recordedAtUtc': recordedAtUtc.toUtc().toIso8601String(),
        'latitude': latitude,
        'longitude': longitude,
        if (speedKph != null) 'speedKph': speedKph,
        if (headingDegrees != null) 'headingDegrees': headingDegrees,
        if (batteryPercent != null) 'batteryPercent': batteryPercent,
      };
}

class FleetJobDto {
  FleetJobDto({
    required this.id,
    required this.title,
    this.description,
    this.vehicleId,
    this.driverId,
    this.personId,
    required this.status,
    this.scheduledAtUtc,
    this.deadlineAtUtc,
    this.completedAtUtc,
    required this.createdAtUtc,
  });

  final String id;
  final String title;
  final String? description;
  final String? vehicleId;
  final String? driverId;
  final String? personId;
  final int status;
  final DateTime? scheduledAtUtc;
  final DateTime? deadlineAtUtc;
  final DateTime? completedAtUtc;
  final DateTime createdAtUtc;

  factory FleetJobDto.fromJson(Map<String, dynamic> j) => FleetJobDto(
        id: j['id'] as String,
        title: j['title'] as String,
        description: j['description'] as String?,
        vehicleId: j['vehicleId'] as String?,
        driverId: j['driverId'] as String?,
        personId: j['personId'] as String?,
        status: (j['status'] is int) ? j['status'] as int : int.parse('${j['status']}'),
        scheduledAtUtc: parseDate(j['scheduledAtUtc']),
        deadlineAtUtc: parseDate(j['deadlineAtUtc']),
        completedAtUtc: parseDate(j['completedAtUtc']),
        createdAtUtc: DateTime.parse(j['createdAtUtc'] as String),
      );
}

DateTime? parseDate(dynamic v) =>
    v == null ? null : DateTime.tryParse(v as String);

class FleetJobActivityDto {
  FleetJobActivityDto({
    required this.id,
    required this.type,
    required this.occurredAtUtc,
    this.latitude,
    this.longitude,
    this.previousStatus,
    this.newStatus,
    this.noteText,
    this.mediaUrl,
    this.mediaMimeType,
    this.originalFileName,
  });

  final String id;
  final int type;
  final DateTime occurredAtUtc;
  final double? latitude;
  final double? longitude;
  final int? previousStatus;
  final int? newStatus;
  final String? noteText;
  final String? mediaUrl;
  final String? mediaMimeType;
  final String? originalFileName;

  factory FleetJobActivityDto.fromJson(Map<String, dynamic> j) =>
      FleetJobActivityDto(
        id: j['id'].toString(),
        type: (j['type'] is int) ? j['type'] as int : int.parse('${j['type']}'),
        occurredAtUtc: DateTime.parse(j['occurredAtUtc'] as String),
        latitude: (j['latitude'] as num?)?.toDouble(),
        longitude: (j['longitude'] as num?)?.toDouble(),
        previousStatus: (j['previousStatus'] as num?)?.toInt(),
        newStatus: (j['newStatus'] as num?)?.toInt(),
        noteText: j['noteText'] as String?,
        mediaUrl: j['mediaUrl'] as String?,
        mediaMimeType: j['mediaMimeType'] as String?,
        originalFileName: j['originalFileName'] as String?,
      );
}

class DriverJobDetailDto {
  DriverJobDetailDto({required this.job, required this.activities});

  final FleetJobDto job;
  final List<FleetJobActivityDto> activities;

  factory DriverJobDetailDto.fromJson(Map<String, dynamic> j) =>
      DriverJobDetailDto(
        job: FleetJobDto.fromJson(j['job'] as Map<String, dynamic>),
        activities: (j['activities'] as List<dynamic>)
            .map((e) => FleetJobActivityDto.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}

class TripRowDto {
  TripRowDto({
    required this.id,
    required this.vehicleId,
    required this.plateNumber,
    required this.startedAtUtc,
    required this.endedAtUtc,
    required this.startLatitude,
    required this.startLongitude,
    required this.endLatitude,
    required this.endLongitude,
    required this.distanceKm,
    required this.durationSeconds,
    required this.idleSeconds,
    this.maxSpeedKph,
    required this.pointCount,
  });

  final String id;
  final String vehicleId;
  final String plateNumber;
  final DateTime startedAtUtc;
  final DateTime endedAtUtc;
  final double startLatitude;
  final double startLongitude;
  final double endLatitude;
  final double endLongitude;
  final double distanceKm;
  final int durationSeconds;
  final int idleSeconds;
  final int? maxSpeedKph;
  final int pointCount;

  factory TripRowDto.fromJson(Map<String, dynamic> j) => TripRowDto(
        id: j['id'] as String,
        vehicleId: j['vehicleId'] as String,
        plateNumber: j['plateNumber'] as String,
        startedAtUtc: DateTime.parse(j['startedAtUtc'] as String),
        endedAtUtc: DateTime.parse(j['endedAtUtc'] as String),
        startLatitude: (j['startLatitude'] as num).toDouble(),
        startLongitude: (j['startLongitude'] as num).toDouble(),
        endLatitude: (j['endLatitude'] as num).toDouble(),
        endLongitude: (j['endLongitude'] as num).toDouble(),
        distanceKm: (j['distanceKm'] as num).toDouble(),
        durationSeconds: (j['durationSeconds'] as num).toInt(),
        idleSeconds: (j['idleSeconds'] as num).toInt(),
        maxSpeedKph: (j['maxSpeedKph'] as num?)?.toInt(),
        pointCount: (j['pointCount'] as num).toInt(),
      );
}

class IncidentDto {
  IncidentDto({
    required this.id,
    this.vehicleId,
    this.driverId,
    this.personId,
    required this.title,
    this.description,
    required this.severity,
    required this.occurredAtUtc,
    this.createdAtUtc,
  });

  final String id;
  final String? vehicleId;
  final String? driverId;
  final String? personId;
  final String title;
  final String? description;
  final int severity;
  final DateTime occurredAtUtc;
  final DateTime? createdAtUtc;

  factory IncidentDto.fromJson(Map<String, dynamic> j) => IncidentDto(
        id: j['id'] as String,
        vehicleId: j['vehicleId'] as String?,
        driverId: j['driverId'] as String?,
        personId: j['personId'] as String?,
        title: j['title'] as String,
        description: j['description'] as String?,
        severity: (j['severity'] is int) ? j['severity'] as int : int.parse('${j['severity']}'),
        occurredAtUtc: DateTime.parse(j['occurredAtUtc'] as String),
        createdAtUtc: j['createdAtUtc'] != null
            ? DateTime.tryParse(j['createdAtUtc'] as String)
            : null,
      );
}
