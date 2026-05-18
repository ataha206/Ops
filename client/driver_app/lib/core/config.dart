/// API base URL without trailing slash.
///
/// - **Android emulator:** host machine is `10.0.2.2` (default below).
/// - **Physical phone (USB/Wi‑Fi):** use your PC LAN IPv4, same Wi‑Fi as the phone, e.g.
///   `flutter run --dart-define=API_BASE=http://192.168.1.8:5095`
///   The API must listen on `0.0.0.0:5095`, not only localhost.
class ApiConfig {
  static const String baseUrl = String.fromEnvironment(
    'API_BASE',
    defaultValue: 'http://192.168.1.8:5095',
  );

  static const String flavorBanner = String.fromEnvironment(
    'FLAVOR_BANNER',
    defaultValue: 'DEV',
  );

  /// إن وُجدت (مثلاً `ws://192.168.1.8:7880`) تُستخدَم بدل عنوان LiveKit القادم من الـ API — مهم للهاتف عندما يعيد API `127.0.0.1`.
  static const String liveKitUrlOverride = String.fromEnvironment(
    'LIVEKIT_URL',
    defaultValue: '',
  );
}
