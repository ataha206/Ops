import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:go_router/go_router.dart';

import 'core/api_client.dart';
import 'core/app_locale.dart';
import 'core/config.dart';
import 'core/rocab_theme.dart';
import 'core/session_store.dart';
import 'features/auth/login_page.dart';
import 'features/home/home_page.dart';
import 'features/incidents/incidents_page.dart';
import 'features/inspections/inspections_page.dart';
import 'features/navigation/maps_launch_page.dart';
import 'features/panic/panic_page.dart';
import 'features/ptt/ptt_page.dart';
import 'features/tasks/task_detail_page.dart';
import 'features/tasks/tasks_page.dart';
import 'features/trips/trips_page.dart';

class FleetDriverApp extends StatelessWidget {
  FleetDriverApp({super.key, required this.session});

  final SessionStore session;

  late final ApiClient _api = ApiClient(session: session);
  late final GoRouter _router = GoRouter(
    initialLocation: session.hasToken ? '/home' : '/login',
    refreshListenable: session,
    redirect: (context, state) {
      final loggedIn = session.hasToken;
      final loggingIn = state.matchedLocation == '/login';
      if (!loggedIn && !loggingIn) return '/login';
      if (loggedIn && loggingIn) return '/home';
      return null;
    },
    routes: [
      GoRoute(
        path: '/login',
        builder: (context, state) => LoginPage(session: session, api: _api),
      ),
      GoRoute(
        path: '/home',
        builder: (context, state) => HomePage(session: session, api: _api),
        routes: [
          GoRoute(
            path: 'tasks/:jobId',
            builder: (context, state) => TaskDetailPage(
              api: _api,
              jobId: state.pathParameters['jobId']!,
            ),
          ),
          GoRoute(
            path: 'tasks',
            builder: (context, state) => TasksPage(api: _api),
          ),
          GoRoute(
            path: 'nav',
            builder: (context, state) => const MapsLaunchPage(),
          ),
          GoRoute(
            path: 'trips',
            builder: (context, state) => TripsPage(api: _api),
          ),
          GoRoute(
            path: 'inspections',
            builder: (context, state) => const InspectionsPage(),
          ),
          GoRoute(
            path: 'panic',
            builder: (context, state) => const PanicPage(),
          ),
          GoRoute(
            path: 'ptt',
            builder: (context, state) =>
                PttPage(session: session, api: _api),
          ),
          GoRoute(
            path: 'incidents',
            builder: (context, state) => IncidentsPage(api: _api),
          ),
        ],
      ),
    ],
  );

  @override
  Widget build(BuildContext context) {
    return ValueListenableBuilder<Locale>(
      valueListenable: appLocaleNotifier,
      builder: (context, locale, _) {
        return MaterialApp.router(
          title: 'ROCAB Driver',
          theme: RocabTheme.light(),
          locale: locale,
          supportedLocales: const [
            Locale('ar'),
            Locale('en'),
          ],
          localizationsDelegates: const [
            GlobalMaterialLocalizations.delegate,
            GlobalWidgetsLocalizations.delegate,
            GlobalCupertinoLocalizations.delegate,
          ],
          routerConfig: _router,
          builder: (context, child) => Banner(
            message: ApiConfig.flavorBanner,
            location: BannerLocation.topEnd,
            textDirection: TextDirection.ltr,
            color: RocabTheme.primaryDark,
            textStyle: TextStyle(
              fontFamily: RocabTheme.fontFamily,
              color: RocabTheme.onDarkText,
              fontSize: 10,
              fontWeight: FontWeight.w600,
            ),
            child: child,
          ),
        );
      },
    );
  }
}
