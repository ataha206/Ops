import 'dart:async';

import 'package:flutter/foundation.dart'
    show defaultTargetPlatform, kIsWeb, TargetPlatform;
import 'package:flutter/material.dart';
import 'package:geolocator/geolocator.dart';
import 'package:go_router/go_router.dart';
import 'package:google_maps_flutter/google_maps_flutter.dart';

import '../../core/api_client.dart';
import '../../core/app_locale.dart';
import '../../core/config.dart';
import '../../core/driver_telemetry_service.dart';
import '../../core/rocab_theme.dart';
import '../../core/session_store.dart';
import '../../core/telemetry_prefs.dart';
import '../ptt/driver_ptt_panel.dart';
import 'driver_map_marker.dart';

class HomePage extends StatefulWidget {
  const HomePage({super.key, required this.session, required this.api});

  final SessionStore session;
  final ApiClient api;

  @override
  State<HomePage> createState() => _HomePageState();
}

class _HomePageState extends State<HomePage> {
  final GlobalKey<ScaffoldState> _scaffoldKey = GlobalKey<ScaffoldState>();
  GoogleMapController? _mapController;

  DriverMeDto? _me;
  Object? _meError;
  String? _telemetryVehicleId;

  LatLng? _driverLatLng;
  StreamSubscription<Position>? _posSub;
  bool _followUser = true;
  bool _programmaticCamera = false;

  /// م/s — لحساب زوم الكاميرا (و -1 من النظام يُعامل كغير معروف).
  double _speedMps = 0;

  /// اتجاه العلامة بالدرجات (شمال = 0) عندما تتوفر سرعة كافية.
  double _markerHeadingDeg = 0;

  /// وضع متابعة: الخريطة بـ [bearing] = الاتجاه فتبقى أيقونة السهم لأعلى الشاشة (أمام السير).
  bool _headingUpFollow = false;
  double? _lastFollowZoom;
  DateTime? _lastZoomCameraAt;
  BitmapDescriptor? _driverMarkerIcon;

  /// تتبع مع زوم عالي ثابت (بدون زوم حسب السرعة).
  bool _followLockedHighZoom = false;

  static const double _lockedFollowZoomLevel = 18.0;

  /// آخر وقت تم فيه طلب أيقونة لأن [devicePixelRatio] قد يتغيّر.
  double? _markerIconDpr;
  int? _navPuckRevisionLoaded;

  /// Replaced on first GPS fix (approx. area from design screenshots).
  static const LatLng _initialTarget = LatLng(31.95, 35.18);

  @override
  void initState() {
    super.initState();
    unawaited(_bootstrap());
    if (!kIsWeb) {
      unawaited(_startMapLocationStream());
    }
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) unawaited(_ensureDriverMarkerIcon());
    });
  }

  @override
  void dispose() {
    _posSub?.cancel();
    super.dispose();
  }

  bool _isAr(BuildContext context) =>
      Localizations.localeOf(context).languageCode == 'ar';

  String _txt(BuildContext context, {required String ar, required String en}) =>
      _isAr(context) ? ar : en;

  /// تكبير عند التوقف، توسعة تدريجية مع السرعة (كم/س) لتقليل الاهتزاز البصري.
  static double _zoomForSpeedMps(double mps) {
    var m = mps;
    if (m.isNaN || m < 0) m = 0;
    final kph = m * 3.6;
    if (kph < 3) return 17.2;
    if (kph < 28) return 16.0;
    if (kph < 65) return 14.4;
    return 12.9;
  }

  /// يبني زوماً من السرعة ثم يقرّبه لأقرب مستوى صحيح على الخريطة (تثبيت أوضح بعد إعادة التمركز).
  static double _followZoomForSpeedMps(double mps) {
    return _zoomForSpeedMps(mps).roundToDouble().clamp(3.0, 21.0);
  }

  Future<void> _ensureDriverMarkerIcon() async {
    if (kIsWeb) return;
    final dpr = MediaQuery.devicePixelRatioOf(context);
    if (_driverMarkerIcon != null &&
        _markerIconDpr == dpr &&
        _navPuckRevisionLoaded == kNavPuckMarkerRevision) {
      return;
    }
    final icon = await buildNavPuckMarker(
      primary: RocabTheme.primaryDark,
      onPrimary: RocabTheme.onDarkText,
      devicePixelRatio: dpr,
    );
    if (!mounted) return;
    setState(() {
      _driverMarkerIcon = icon;
      _markerIconDpr = dpr;
      _navPuckRevisionLoaded = kNavPuckMarkerRevision;
    });
  }

  Future<void> _bootstrap() async {
    await _loadMe();
    if (!mounted) return;
    await _tryStartTelemetry();
  }

  Future<void> _loadMe() async {
    try {
      final me = await widget.api.driverMe();
      if (!mounted) return;
      setState(() {
        _me = me;
        _meError = null;
        _telemetryVehicleId =
            me.assignedVehicles.isEmpty ? null : me.assignedVehicles.first.id;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _meError = e;
        _me = null;
      });
    }
  }

  Future<void> _tryStartTelemetry() async {
    final hasVehicle =
        _telemetryVehicleId != null && _telemetryVehicleId!.isNotEmpty;
    final hasPerson = widget.session.personId != null &&
        widget.session.personId!.isNotEmpty;

    if (!hasVehicle && !hasPerson) {
      await TelemetryPrefs.setVehicleId(null);
      await DriverTelemetryService.stop();
      return;
    }

    if (kIsWeb) {
      await TelemetryPrefs.setVehicleId(_telemetryVehicleId);
      final tok = widget.session.token;
      if (tok != null && tok.isNotEmpty) {
        await TelemetryPrefs.writeAuth(
          baseUrl: ApiConfig.baseUrl,
          accessToken: tok,
          personId: widget.session.personId,
        );
      }
      return;
    }

    if (!await Geolocator.isLocationServiceEnabled()) {
      return;
    }

    var perm = await Geolocator.checkPermission();
    if (perm == LocationPermission.denied) {
      perm = await Geolocator.requestPermission();
    }
    if (perm == LocationPermission.denied ||
        perm == LocationPermission.deniedForever) {
      return;
    }

    if (defaultTargetPlatform == TargetPlatform.iOS &&
        perm == LocationPermission.whileInUse) {
      final upgraded = await Geolocator.requestPermission();
      if (upgraded != LocationPermission.denied &&
          upgraded != LocationPermission.deniedForever) {
        perm = upgraded;
      }
    }

    await TelemetryPrefs.setVehicleId(_telemetryVehicleId);
    final tok = widget.session.token;
    if (tok != null && tok.isNotEmpty) {
      await TelemetryPrefs.writeAuth(
        baseUrl: ApiConfig.baseUrl,
        accessToken: tok,
        personId: widget.session.personId,
      );
    }
    await DriverTelemetryService.start();
  }

  Future<void> _onVehicleSelected(String? id) async {
    if (id == null) return;
    setState(() => _telemetryVehicleId = id);
    await TelemetryPrefs.setVehicleId(id);
    await _tryStartTelemetry();
  }

  Future<bool> _ensureLocationForMap() async {
    if (kIsWeb) return false;
    if (!await Geolocator.isLocationServiceEnabled()) return false;
    var perm = await Geolocator.checkPermission();
    if (perm == LocationPermission.denied) {
      perm = await Geolocator.requestPermission();
    }
    if (perm == LocationPermission.denied ||
        perm == LocationPermission.deniedForever) {
      return false;
    }
    return true;
  }

  Future<void> _startMapLocationStream() async {
    if (!await _ensureLocationForMap()) return;

    try {
      final first = await Geolocator.getCurrentPosition();
      if (!mounted) return;
      _applyPosition(first);
    } catch (_) {
      /* first fix can briefly fail */
    }

    final sub = Geolocator.getPositionStream(
      locationSettings: const LocationSettings(
        accuracy: LocationAccuracy.high,
        distanceFilter: 8,
      ),
    ).listen(_applyPosition);

    if (!mounted) {
      await sub.cancel();
      return;
    }
    setState(() {
      _posSub?.cancel();
      _posSub = sub;
    });
  }

  void _animateFollowCamera(LatLng ll, double zoom, double bearing) {
    final c = _mapController;
    if (c == null) return;
    _programmaticCamera = true;
    unawaited(
      c
          .animateCamera(
            CameraUpdate.newCameraPosition(
              CameraPosition(
                target: ll,
                zoom: zoom,
                bearing: bearing,
                tilt: 0,
              ),
            ),
          )
          .then((_) {
            if (mounted) _programmaticCamera = false;
          }),
    );
  }

  void _applyPosition(Position pos) {
    if (!mounted) return;
    final ll = LatLng(pos.latitude, pos.longitude);
    var spd = pos.speed;
    if (spd.isNaN || spd < 0) spd = 0;

    final h = pos.heading;
    final headingOk = !h.isNaN && h >= 0 && h <= 360;
    setState(() {
      _driverLatLng = ll;
      _speedMps = spd;
      if (headingOk && spd >= 0.5) {
        _markerHeadingDeg = h;
      }
      _headingUpFollow = _followUser && headingOk && spd >= 0.5;
    });

    if (!_followUser || _mapController == null) return;

    final bearing = (headingOk && spd >= 0.5) ? h : 0.0;

    if (_followLockedHighZoom) {
      const zoom = _lockedFollowZoomLevel;
      _lastFollowZoom = zoom;
      _animateFollowCamera(ll, zoom, bearing);
      return;
    }

    final zoomTarget = _followZoomForSpeedMps(spd);
    final now = DateTime.now();
    final zoomDelta =
        _lastFollowZoom == null ? 1.0 : (zoomTarget - _lastFollowZoom!).abs();
    final zoomCooldownOk = _lastZoomCameraAt == null ||
        now.difference(_lastZoomCameraAt!) >= const Duration(milliseconds: 1400);
    final shouldZoom = zoomDelta >= 0.45 && zoomCooldownOk;

    final zoom = shouldZoom ? zoomTarget : (_lastFollowZoom ?? zoomTarget);
    if (shouldZoom) {
      _lastFollowZoom = zoomTarget;
      _lastZoomCameraAt = now;
    } else {
      _lastFollowZoom ??= zoomTarget;
    }

    _animateFollowCamera(ll, zoom, bearing);
  }

  void _toggleFollowLockedZoom() {
    final turningOn = !_followLockedHighZoom;
    setState(() {
      _followLockedHighZoom = turningOn;
      // المتابعة تظل مفعّلة دائماً من هذا الزر؛ إلغاء القفل يعيد زوم السرعة لا يوقف التتبع.
      _followUser = true;
      _headingUpFollow = _speedMps >= 0.5;
    });

    final ll = _driverLatLng;
    final c = _mapController;
    if (ll == null || c == null) return;

    if (turningOn) {
      Future<void>.microtask(() async {
        if (!mounted) return;
        _programmaticCamera = true;
        try {
          await c.animateCamera(
            CameraUpdate.newCameraPosition(
              CameraPosition(
                target: ll,
                zoom: _lockedFollowZoomLevel,
                bearing: (_speedMps >= 0.5) ? _markerHeadingDeg : 0,
                tilt: 0,
              ),
            ),
          );
        } finally {
          if (mounted) {
            _programmaticCamera = false;
            _lastFollowZoom = _lockedFollowZoomLevel;
            _lastZoomCameraAt = DateTime.now();
          }
        }
      });
    } else {
      Future<void>.microtask(() {
        if (!mounted) return;
        final zoom = _followZoomForSpeedMps(_speedMps);
        _lastFollowZoom = zoom;
        _lastZoomCameraAt = DateTime.now();
        final bearing = (_speedMps >= 0.5) ? _markerHeadingDeg : 0.0;
        _animateFollowCamera(ll, zoom, bearing);
      });
    }
  }

  void _onCameraMoveStarted() {
    if (_programmaticCamera) return;
    if (_followUser) {
      setState(() {
        _followUser = false;
        _followLockedHighZoom = false;
        _headingUpFollow = false;
      });
    }
  }

  Set<Marker> _buildMarkers(BuildContext context) {
    final ll = _driverLatLng;
    if (ll == null) return {};
    final puck = _driverMarkerIcon;
    final fallback =
        BitmapDescriptor.defaultMarkerWithHue(BitmapDescriptor.hueViolet);
    final icon = puck ?? fallback;
    final usePuck = puck != null;
    return {
      Marker(
        markerId: const MarkerId('driver'),
        position: ll,
        icon: icon,
        rotation: usePuck
            ? (_headingUpFollow ? 0 : _markerHeadingDeg)
            : 0,
        anchor: usePuck ? const Offset(0.5, 0.5) : const Offset(0.5, 1.0),
        flat: usePuck,
        infoWindow: InfoWindow(
          title: _txt(context, ar: 'ركاب', en: 'Driver'),
        ),
      ),
    };
  }

  Widget _buildMapLayer(BuildContext context) {
    if (kIsWeb) {
      return ColoredBox(
        color: const Color(0xFFE8E8E8),
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Text(
              'الخريطة على الويب تتطلّب إعداد مفتاح خرائط Google للويب.\n'
              'For the full map use Android or iOS.',
              textAlign: TextAlign.center,
              style: TextStyle(color: Colors.grey.shade800, fontSize: 15),
            ),
          ),
        ),
      );
    }

    final target = _driverLatLng ?? _initialTarget;
    return GoogleMap(
      initialCameraPosition: CameraPosition(
        target: target,
        zoom: 16,
        bearing: 0,
        tilt: 0,
      ),
      markers: _buildMarkers(context),
      myLocationButtonEnabled: false,
      zoomControlsEnabled: false,
      mapToolbarEnabled: false,
      compassEnabled: true,
      onMapCreated: (c) {
        _mapController = c;
        final ll = _driverLatLng;
        if (ll != null) {
          final z = _followLockedHighZoom
              ? _lockedFollowZoomLevel
              : _followZoomForSpeedMps(_speedMps);
          final b = (_speedMps >= 0.5) ? _markerHeadingDeg : 0.0;
          _lastFollowZoom = z;
          unawaited(
            c.animateCamera(
              CameraUpdate.newCameraPosition(
                CameraPosition(target: ll, zoom: z, bearing: b, tilt: 0),
              ),
            ),
          );
        }
      },
      onCameraMoveStarted: _onCameraMoveStarted,
    );
  }

  Widget _topFilterStrip(BuildContext context) {
    return DecoratedBox(
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(20),
        boxShadow: [
          BoxShadow(
            color: Colors.black.withValues(alpha: 0.08),
            blurRadius: 12,
          ),
        ],
      ),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 6, horizontal: 4),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            IconButton(
              tooltip: _txt(context, ar: 'تصفية', en: 'Filter'),
              onPressed: () {
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(
                    content: Text(
                      _txt(context, ar: 'قريباً', en: 'Coming soon'),
                    ),
                  ),
                );
              },
              icon: const Icon(Icons.filter_list_rounded),
            ),
            Icon(
              Icons.check_circle,
              color: Theme.of(context).colorScheme.primary,
              size: 22,
            ),
            const SizedBox(height: 4),
            Container(
              width: 14,
              height: 14,
              decoration: const BoxDecoration(
                color: Colors.green,
                shape: BoxShape.circle,
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _sideActionButton(
    BuildContext context, {
    required IconData icon,
    required String labelAr,
    required String labelEn,
    required VoidCallback onTap,
    Color? iconColor,
    bool selected = false,
  }) {
    final cs = Theme.of(context).colorScheme;
    final border = selected ? cs.primary : null;
    return Material(
      color: selected ? cs.primaryContainer.withValues(alpha: 0.65) : Colors.white,
      elevation: selected ? 4 : 3,
      borderRadius: BorderRadius.circular(14),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(14),
        child: Container(
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(14),
            border: border != null ? Border.all(color: border, width: 2) : null,
          ),
          child: SizedBox(
            width: 84,
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 10, horizontal: 6),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Icon(icon, color: iconColor ?? cs.primary, size: 26),
                  const SizedBox(height: 6),
                  Text(
                    _txt(context, ar: labelAr, en: labelEn),
                    textAlign: TextAlign.center,
                    style: const TextStyle(fontSize: 11, height: 1.15),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _sideActions(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    return Column(
      mainAxisAlignment: MainAxisAlignment.center,
      children: [
        _sideActionButton(
          context,
          icon:
              _followLockedHighZoom ? Icons.gps_fixed_rounded : Icons.navigation_rounded,
          labelAr: _followLockedHighZoom ? 'قريب — مفعّل' : 'تقريب / تثبيت',
          labelEn: _followLockedHighZoom ? 'Near — on' : 'Near / lock',
          selected: _followLockedHighZoom,
          iconColor: _followLockedHighZoom ? cs.primary : const Color(0xFF7B68EE),
          onTap: _toggleFollowLockedZoom,
        ),
        const SizedBox(height: 10),
        _sideActionButton(
          context,
          icon: Icons.call_rounded,
          labelAr: 'اتصال',
          labelEn: 'Call',
          iconColor: Colors.green,
          onTap: () {
            ScaffoldMessenger.of(context).showSnackBar(
              SnackBar(
                content: Text(
                  _txt(
                    context,
                    ar: 'رقم الهاتف غير متوفر في البيانات بعد.',
                    en: 'Phone number not available in profile yet.',
                  ),
                ),
              ),
            );
          },
        ),
        const SizedBox(height: 10),
        _sideActionButton(
          context,
          icon: Icons.chat_bubble_outline_rounded,
          labelAr: 'الدردشة',
          labelEn: 'Chat',
          onTap: () {
            ScaffoldMessenger.of(context).showSnackBar(
              SnackBar(
                content: Text(
                  _txt(context, ar: 'قريباً', en: 'Coming soon'),
                ),
              ),
            );
          },
        ),
        const SizedBox(height: 10),
        _sideActionButton(
          context,
          icon: Icons.assignment_turned_in_outlined,
          labelAr: 'مهامي',
          labelEn: 'My tasks',
          onTap: () => context.push('/home/tasks'),
        ),
      ],
    );
  }

  Widget _buildDrawer(BuildContext context) {
    final me = _me;
    final name = me == null
        ? _txt(context, ar: 'السائق', en: 'Driver')
        : '${me.firstName} ${me.lastName}'.trim();

    return Drawer(
      child: ListView(
        padding: EdgeInsets.zero,
        children: [
          UserAccountsDrawerHeader(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                colors: [
                  Theme.of(context).colorScheme.primary,
                  Theme.of(context).colorScheme.primaryContainer,
                ],
                begin: AlignmentDirectional.topStart,
                end: AlignmentDirectional.bottomEnd,
              ),
            ),
            currentAccountPicture: const CircleAvatar(
              backgroundColor: Colors.white24,
              child: Icon(Icons.directions_bus_filled, color: Colors.white),
            ),
            accountName: Text(
              name,
              style: const TextStyle(
                fontWeight: FontWeight.bold,
                fontSize: 18,
              ),
            ),
            accountEmail: Text(
              me?.personId ?? me?.driverId ?? '--',
              style: const TextStyle(color: Colors.white70),
            ),
          ),
          ListTile(
            leading: const Icon(Icons.language),
            title: Text(_txt(context, ar: 'تغيير اللغة', en: 'Change language')),
            onTap: () {
              final next = _isAr(context) ? const Locale('en') : const Locale('ar');
              appLocaleNotifier.value = next;
              Navigator.pop(context);
            },
          ),
          ListTile(
            leading: const Icon(Icons.notifications_none_rounded),
            title: Text(_txt(context, ar: 'الإشعارات', en: 'Notifications')),
            onTap: () {
              Navigator.pop(context);
              ScaffoldMessenger.of(context).showSnackBar(
                SnackBar(
                  content: Text(_txt(context, ar: 'قريباً', en: 'Coming soon')),
                ),
              );
            },
          ),
          ListTile(
            leading: const Icon(Icons.edit_outlined),
            title: Text(_txt(context, ar: 'تحديث البيانات', en: 'Refresh profile')),
            onTap: () async {
              Navigator.pop(context);
              await _loadMe();
              if (context.mounted) await _tryStartTelemetry();
            },
          ),
          const Divider(),
          ListTile(
            leading: const Icon(Icons.assignment_outlined),
            title: Text(_txt(context, ar: 'مهامي', en: 'Tasks')),
            onTap: () {
              Navigator.pop(context);
              context.push('/home/tasks');
            },
          ),
          ListTile(
            leading: const Icon(Icons.navigation_outlined),
            title: Text(_txt(context, ar: 'الملاحة', en: 'Navigation')),
            subtitle: Text(
              _txt(context, ar: 'فتح إحداثيات في تطبيق الخرائط', en: 'Open coordinates in maps app'),
              style: Theme.of(context).textTheme.bodySmall,
            ),
            onTap: () {
              Navigator.pop(context);
              context.push('/home/nav');
            },
          ),
          ListTile(
            leading: const Icon(Icons.route_outlined),
            title: Text(_txt(context, ar: 'رحلاتي', en: 'Trip history')),
            onTap: () {
              Navigator.pop(context);
              context.push('/home/trips');
            },
          ),
          ListTile(
            leading: const Icon(Icons.fact_check_outlined),
            title: Text(_txt(context, ar: 'التفتيش', en: 'Inspections')),
            onTap: () {
              Navigator.pop(context);
              context.push('/home/inspections');
            },
          ),
          ListTile(
            leading: const Icon(Icons.campaign_outlined),
            title: Text(_txt(context, ar: 'الحوادث', en: 'Incidents')),
            onTap: () {
              Navigator.pop(context);
              context.push('/home/incidents');
            },
          ),
          ListTile(
            leading: const Icon(Icons.mic_none),
            title: Text(_txt(context, ar: 'زر الصوت', en: 'Push-to-talk')),
            subtitle: Text(
              _txt(
                context,
                ar: 'متاح في الشريط السفلي؛ صفحة تفاصيل من هنا.',
                en: 'Available on the home bottom bar; open full page here.',
              ),
              style: Theme.of(context).textTheme.bodySmall,
            ),
            onTap: () {
              Navigator.pop(context);
              context.push('/home/ptt');
            },
          ),
          ListTile(
            leading: Icon(Icons.emergency_outlined, color: Theme.of(context).colorScheme.error),
            title: Text(
              _txt(context, ar: 'إنذار طوارئ', en: 'Panic'),
              style: TextStyle(color: Theme.of(context).colorScheme.error, fontWeight: FontWeight.w600),
            ),
            onTap: () {
              Navigator.pop(context);
              context.push('/home/panic');
            },
          ),
          const Divider(),
          ListTile(
            leading: Icon(Icons.logout, color: Theme.of(context).colorScheme.error),
            title: Text(_txt(context, ar: 'تسجيل الخروج', en: 'Log out')),
            onTap: () async {
              await widget.session.clear();
              if (context.mounted) context.go('/login');
            },
          ),
        ],
      ),
    );
  }

  Widget _bottomPanel(BuildContext context) {
    final me = _me;
    if (me == null || me.assignedVehicles.length <= 1) {
      return const SizedBox.shrink();
    }
    return Card(
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
        child: DropdownMenu<String>(
          key: ValueKey(_telemetryVehicleId),
          initialSelection: _telemetryVehicleId,
          width: MediaQuery.sizeOf(context).width - 64,
          label: Text(_txt(context, ar: 'المركبة للتتبع', en: 'Vehicle for GPS')),
          dropdownMenuEntries: [
            for (final v in me.assignedVehicles)
              DropdownMenuEntry<String>(
                value: v.id,
                label: v.plateNumber,
              ),
          ],
          onSelected: _onVehicleSelected,
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      key: _scaffoldKey,
      drawer: _buildDrawer(context),
      body: Stack(
        fit: StackFit.expand,
        children: [
          Positioned.fill(child: _buildMapLayer(context)),
          SafeArea(
            child: Stack(
              children: [
                PositionedDirectional(
                  top: 4,
                  end: 8,
                  child: _topFilterStrip(context),
                ),
                PositionedDirectional(
                  top: 4,
                  start: 8,
                  child: Material(
                    color: Colors.white,
                    elevation: 2,
                    borderRadius: BorderRadius.circular(12),
                    child: IconButton(
                      icon: const Icon(Icons.menu_rounded),
                      onPressed: () =>
                          _scaffoldKey.currentState?.openDrawer(),
                    ),
                  ),
                ),
                PositionedDirectional(
                  start: 6,
                  top: 72,
                  bottom: kIsWeb ? 200 : 280,
                  child: Align(
                    alignment: Alignment.center,
                    child: _sideActions(context),
                  ),
                ),
                Positioned(
                  left: 12,
                  right: 12,
                  bottom: 16,
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      if (!kIsWeb) ...[
                        DriverPttPanel(
                          session: widget.session,
                          api: widget.api,
                          variant: DriverPttPanelVariant.homeStrip,
                        ),
                        const SizedBox(height: 10),
                      ],
                      _bottomPanel(context),
                    ],
                  ),
                ),
              ],
            ),
          ),
          if (_meError != null && _me == null)
            Positioned(
              left: 12,
              right: 12,
              top: MediaQuery.paddingOf(context).top + 56,
              child: Card(
                color: Theme.of(context).colorScheme.errorContainer,
                child: ListTile(
                  title: Text(
                    _txt(
                      context,
                      ar: 'تعذّر تحميل الملف الشخصي',
                      en: 'Could not load driver profile',
                    ),
                    style: TextStyle(
                      color: Theme.of(context).colorScheme.onErrorContainer,
                    ),
                  ),
                  subtitle: Text(
                    '$_meError',
                    style: TextStyle(
                      color: Theme.of(context)
                          .colorScheme
                          .onErrorContainer
                          .withValues(alpha: 0.9),
                    ),
                  ),
                  trailing: IconButton(
                    icon: const Icon(Icons.refresh),
                    onPressed: () async {
                      await _loadMe();
                      if (context.mounted) await _tryStartTelemetry();
                    },
                  ),
                ),
              ),
            ),
        ],
      ),
    );
  }
}
