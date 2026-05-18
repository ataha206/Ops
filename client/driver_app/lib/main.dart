import 'package:flutter/material.dart';

import 'app.dart';
import 'core/config.dart';
import 'core/driver_telemetry_service.dart';
import 'core/session_store.dart';
import 'core/telemetry_prefs.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await configureDriverTelemetryService();
  final session = SessionStore();
  await session.init();
  if (session.hasToken && session.token != null) {
    await TelemetryPrefs.writeAuth(
      baseUrl: ApiConfig.baseUrl,
      accessToken: session.token!,
    );
  }
  runApp(FleetDriverApp(session: session));
}
