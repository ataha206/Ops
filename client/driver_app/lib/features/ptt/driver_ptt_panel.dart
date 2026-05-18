import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_webrtc/flutter_webrtc.dart' as rtc;
import 'package:livekit_client/livekit_client.dart';
import 'package:permission_handler/permission_handler.dart';

import '../../core/api_client.dart';
import '../../core/config.dart';
import '../../core/session_store.dart';

enum _PttAudience { all, dispatch, peerDriver }

enum DriverPttPanelVariant {
  /// شريط سفلي في الشاشة الرئيسية — اتصال تلقائي، واجهة مدمجة.
  homeStrip,

  /// صفحة كاملة (من القائمة) — نفس المحتوى مع مساحة ومعلومات إضافية.
  fullPage,
}

/// Push-to-talk عبر LiveKit — يُستخدم في الشاشة الرئيسية أو صفحة مخصصة.
class DriverPttPanel extends StatefulWidget {
  const DriverPttPanel({
    super.key,
    required this.session,
    required this.api,
    this.variant = DriverPttPanelVariant.homeStrip,
  });

  final SessionStore session;
  final ApiClient api;
  final DriverPttPanelVariant variant;

  bool get _autoConnectOnMount => variant == DriverPttPanelVariant.homeStrip;

  bool get _embedded => variant == DriverPttPanelVariant.homeStrip;

  @override
  State<DriverPttPanel> createState() => _DriverPttPanelState();
}

class _DriverPttPanelState extends State<DriverPttPanel> {
  /// افتراضياً قناة الإدارة / العمليات (نفس غرفة dispatch في الويب).
  _PttAudience _audience = _PttAudience.dispatch;
  String? _selectedDriverId;
  List<DriverListItemDto> _drivers = [];
  bool _loadingDrivers = true;
  String? _driversError;

  Room? _room;
  EventsListener<RoomEvent>? _roomListener;
  bool _connecting = false;
  bool _connected = false;
  String? _status;
  String? _error;
  bool _pttHeld = false;

  /// لوحة الشريط السفلي: عرض كامل أو شريط مصغّر (الاتصال يبقى نشطاً).
  bool _stripMinimized = false;

  @override
  void initState() {
    super.initState();
    if (!kIsWeb) {
      unawaited(_loadDrivers());
    }
    if (widget._autoConnectOnMount && !kIsWeb) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (!mounted) return;
        unawaited(_connect());
      });
    }
  }

  @override
  void dispose() {
    unawaited(_disconnectRoom());
    super.dispose();
  }

  Future<void> _loadDrivers() async {
    setState(() {
      _loadingDrivers = true;
      _driversError = null;
    });
    try {
      final list = await widget.api.listTenantDrivers();
      final me = widget.session.fieldIdentityId;
      if (!mounted) return;
      setState(() {
        _drivers = [
          for (final d in list)
            if (me == null || d.id != me) d,
        ];
        _loadingDrivers = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _driversError = '$e';
        _loadingDrivers = false;
      });
    }
  }

  String _roomNameForAudience() {
    final tid = widget.session.tenantId;
    if (tid == null || tid.isEmpty) {
      throw StateError('No tenant');
    }
    switch (_audience) {
      case _PttAudience.all:
      case _PttAudience.dispatch:
        return 'ptt:${tid.toLowerCase()}:dispatch';
      case _PttAudience.peerDriver:
        final my = widget.session.fieldIdentityId;
        final other = _selectedDriverId;
        if (my == null || other == null || other.isEmpty) {
          throw StateError('Driver target required');
        }
        final a = my.compareTo(other) <= 0 ? my : other;
        final b = my.compareTo(other) <= 0 ? other : my;
        return 'ptt:${tid.toLowerCase()}:dm:$a:$b';
    }
  }

  String _resolveWsUrl(String fromApi) {
    const override = ApiConfig.liveKitUrlOverride;
    if (override.isNotEmpty) return override.trim();
    if (kIsWeb) return fromApi.trim();
    return _rewriteLiveKitHostIfLoopback(fromApi.trim());
  }

  String _rewriteLiveKitHostIfLoopback(String liveKitUrl) {
    try {
      final api = Uri.parse(ApiConfig.baseUrl);
      final lk = Uri.parse(liveKitUrl);
      final h = lk.host.toLowerCase();
      if (h != '127.0.0.1' && h != 'localhost' && h != '::1') {
        return liveKitUrl;
      }
      if (api.host.isEmpty) return liveKitUrl;
      return lk.replace(host: api.host).toString();
    } catch (_) {
      return liveKitUrl;
    }
  }

  Future<void> _refreshMobilePlayback(Room room) async {
    try {
      await room.startAudio();
    } catch (_) {}
    try {
      await room.setSpeakerOn(true);
    } catch (_) {}
  }

  Future<void> _activateAndroidMediaPlaybackForRemoteListen() async {
    if (kIsWeb || defaultTargetPlatform != TargetPlatform.android) return;
    try {
      await rtc.Helper.setAndroidAudioConfiguration(rtc.AndroidAudioConfiguration.media);
      await rtc.Helper.setSpeakerphoneOn(true);
    } catch (_) {}
  }

  Future<void> _ensureSubscribedRemoteAudio(Room room) async {
    for (final participant in room.remoteParticipants.values) {
      for (final pub in participant.audioTrackPublications) {
        if (pub.subscribed) continue;
        try {
          await pub.subscribe();
        } catch (_) {}
      }
    }
  }

  Future<void> _connect() async {
    if (kIsWeb) return;
    if (_audience == _PttAudience.peerDriver &&
        (_selectedDriverId == null || _selectedDriverId!.isEmpty)) {
      setState(() => _error = _t(ar: 'اختر سائقاً', en: 'Pick a driver'));
      return;
    }

    setState(() {
      _connecting = true;
      _error = null;
      _status = _t(ar: 'جاري الاتصال…', en: 'Connecting…');
    });

    try {
      final mic = await Permission.microphone.request();
      if (!mic.isGranted) {
        if (!mounted) return;
        setState(() {
          _connecting = false;
          _error = _t(ar: 'يلزم السماح بالميكروفون للـ PTT', en: 'Microphone permission is required for PTT');
          _status = null;
        });
        return;
      }

      final roomName = _roomNameForAudience();
      final token = await widget.api.requestLiveKitToken(roomName);
      final url = _resolveWsUrl(token.serverUrl);

      await _disconnectRoom();

      final room = Room(
        roomOptions: const RoomOptions(
          defaultAudioCaptureOptions: AudioCaptureOptions(
            stopAudioCaptureOnMute: false,
          ),
        ),
      );
      final roomListener = room.createListener()
        ..on<TrackSubscribedEvent>((event) async {
          if (event.track.kind != TrackType.AUDIO) return;
          await _ensureSubscribedRemoteAudio(room);
          await _activateAndroidMediaPlaybackForRemoteListen();
          await _refreshMobilePlayback(room);
        })
        ..on<ParticipantConnectedEvent>((_) async {
          await _ensureSubscribedRemoteAudio(room);
          await _refreshMobilePlayback(room);
        })
        ..on<TrackPublishedEvent>((event) async {
          if (event.publication.kind != TrackType.AUDIO) return;
          try {
            await event.publication.subscribe();
          } catch (_) {}
          await _activateAndroidMediaPlaybackForRemoteListen();
          await _refreshMobilePlayback(room);
        });

      try {
        await room.connect(url, token.accessToken, connectOptions: const ConnectOptions(autoSubscribe: true));
        await room.localParticipant?.setMicrophoneEnabled(false);
        await _ensureSubscribedRemoteAudio(room);
        await _refreshMobilePlayback(room);
      } catch (e) {
        try {
          await roomListener.dispose();
        } catch (_) {}
        try {
          await room.disconnect();
        } catch (_) {}
        rethrow;
      }

      _roomListener = roomListener;
      _room = room;

      if (!mounted) {
        await _disconnectRoom();
        return;
      }
      setState(() {
        _connected = true;
        _connecting = false;
        _status = _t(ar: 'متصل — اضغط مع الاستمرار للتحدث', en: 'Connected — hold to talk');
      });
    } catch (e) {
      await _disconnectRoom();
      if (!mounted) return;
      setState(() {
        _connecting = false;
        _connected = false;
        _error = '$e';
        _status = null;
      });
    }
  }

  Future<void> _rejoinAfterConfigChange() async {
    await _disconnectRoom();
    if (!mounted) return;
    await _connect();
  }

  Future<void> _disconnectAndPromptPickDriver() async {
    await _disconnectRoom();
    if (!mounted) return;
    setState(() {
      _error = _t(ar: 'اختر سائقاً', en: 'Pick a driver');
      _status = _t(ar: 'غير متصل', en: 'Disconnected');
    });
  }

  Future<void> _onAudienceSegmentChanged(Set<_PttAudience> s) async {
    final next = s.first;
    setState(() {
      _audience = next;
      _error = null;
    });
    if (!_connected) return;
    if (_audience == _PttAudience.peerDriver &&
        (_selectedDriverId == null || _selectedDriverId!.isEmpty)) {
      await _disconnectAndPromptPickDriver();
      return;
    }
    await _rejoinAfterConfigChange();
  }

  Future<void> _disconnectRoom() async {
    final l = _roomListener;
    _roomListener = null;
    if (l != null) {
      try {
        await l.dispose();
      } catch (_) {}
    }
    final r = _room;
    _room = null;
    if (r != null) {
      try {
        await r.disconnect();
      } catch (_) {}
    }
    if (mounted) {
      setState(() {
        _connected = false;
        _pttHeld = false;
      });
    }
  }

  Future<void> _setTalking(bool on) async {
    if (!_connected || _room == null) return;
    setState(() => _pttHeld = on);
    if (!kIsWeb && defaultTargetPlatform == TargetPlatform.android) {
      try {
        await rtc.Helper.setAndroidAudioConfiguration(
          on ? rtc.AndroidAudioConfiguration.communication : rtc.AndroidAudioConfiguration.media,
        );
        await rtc.Helper.setSpeakerphoneOn(true);
      } catch (_) {}
    }
    try {
      await _room!.localParticipant?.setMicrophoneEnabled(on);
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('$e')));
      }
    }
  }

  bool _isAr(BuildContext context) => Localizations.localeOf(context).languageCode == 'ar';

  String _t({required String ar, required String en}) => _isAr(context) ? ar : en;

  /// سطر قصير للوضع المصغّر على الشاشة الرئيسية.
  String _stripMinimizedSummary() {
    if (_error != null && _error!.isNotEmpty) {
      final e = _error!.trim();
      if (e.length > 44) return '${e.substring(0, 41)}…';
      return e;
    }
    if (_connecting) return _t(ar: 'جاري الاتصال…', en: 'Connecting…');
    if (_connected) return _t(ar: 'متصل — استقبال صوت', en: 'Connected — receiving audio');
    return _t(ar: 'غير متصل', en: 'Disconnected');
  }

  Widget _stripDisconnectButton(ColorScheme cs) {
    return IconButton(
      tooltip: _t(ar: 'قطع الاتصال', en: 'Disconnect'),
      onPressed: () async {
        await _disconnectRoom();
        if (mounted) {
          setState(() => _status = _t(ar: 'غير متصل', en: 'Disconnected'));
        }
      },
      icon: Icon(Icons.link_off, color: cs.error),
    );
  }

  /// شريط PTT مُصغَّر: استقبال صوت وإمكانية PTT والاتصال دون فقدان الجلسة.
  Widget _buildHomeStripMinimized(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    return Material(
      color: Colors.white,
      elevation: 8,
      shadowColor: Colors.black26,
      borderRadius: BorderRadius.circular(16),
      child: Padding(
        padding: const EdgeInsetsDirectional.only(start: 4, end: 4, top: 4, bottom: 4),
        child: Row(
          children: [
            IconButton(
              tooltip: _t(ar: 'إظهار اللوحة', en: 'Expand panel'),
              onPressed: () => setState(() => _stripMinimized = false),
              icon: Icon(Icons.unfold_more_rounded, color: cs.primary),
            ),
            Icon(
              _connected ? Icons.volume_up_rounded : Icons.volume_mute_rounded,
              color: _connected ? Colors.green.shade700 : cs.outline,
              size: 22,
            ),
            const SizedBox(width: 8),
            Expanded(
              child: Text(
                _stripMinimizedSummary(),
                maxLines: 2,
                overflow: TextOverflow.ellipsis,
                style: Theme.of(context).textTheme.bodySmall,
              ),
            ),
            if (_connecting) ...[
              const SizedBox(
                width: 22,
                height: 22,
                child: CircularProgressIndicator(strokeWidth: 2),
              ),
              const SizedBox(width: 8),
            ],
            if (_connected)
              _pttButton(context, diameter: 52)
            else if (!_connecting)
              IconButton.filledTonal(
                tooltip: _t(ar: 'اتصل بالقناة', en: 'Join channel'),
                onPressed: _connect,
                icon: const Icon(Icons.podcasts_rounded, size: 22),
              ),
            if (_connected) _stripDisconnectButton(cs),
          ],
        ),
      ),
    );
  }

  Widget _channelSelector(BuildContext context) {
    return SingleChildScrollView(
      scrollDirection: Axis.horizontal,
      child: SegmentedButton<_PttAudience>(
        segments: [
          ButtonSegment(
            value: _PttAudience.all,
            label: Text(_t(ar: 'الكل', en: 'All')),
            icon: const Icon(Icons.groups, size: 18),
          ),
          ButtonSegment(
            value: _PttAudience.dispatch,
            label: Text(_t(ar: 'الإدارة', en: 'Ops')),
            icon: const Icon(Icons.headset_mic, size: 18),
          ),
          ButtonSegment(
            value: _PttAudience.peerDriver,
            label: Text(_t(ar: 'سائق', en: 'Driver')),
            icon: const Icon(Icons.person, size: 18),
          ),
        ],
        selected: {_audience},
        onSelectionChanged: (s) => unawaited(_onAudienceSegmentChanged(s)),
      ),
    );
  }

  Widget _peerDriverPicker(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    if (_audience != _PttAudience.peerDriver) return const SizedBox.shrink();
    if (_loadingDrivers) return const LinearProgressIndicator();
    if (_driversError != null) return Text(_driversError!, style: TextStyle(color: cs.error, fontSize: 12));
    return DropdownMenu<String>(
      key: ValueKey(_selectedDriverId),
      initialSelection: _selectedDriverId,
      width: MediaQuery.sizeOf(context).width - 48,
      label: Text(_t(ar: 'السائق', en: 'Driver')),
      dropdownMenuEntries: [
        for (final d in _drivers) DropdownMenuEntry<String>(value: d.id, label: d.displayName),
      ],
      onSelected: (v) {
        setState(() => _selectedDriverId = v);
        if (_connected && _audience == _PttAudience.peerDriver) {
          unawaited(_rejoinAfterConfigChange());
        }
      },
    );
  }

  Widget _pttButton(BuildContext context, {required double diameter}) {
    final cs = Theme.of(context).colorScheme;
    return Listener(
      onPointerDown: (_) => unawaited(_setTalking(true)),
      onPointerUp: (_) => unawaited(_setTalking(false)),
      onPointerCancel: (_) => unawaited(_setTalking(false)),
      child: Material(
        color: _pttHeld ? cs.primary : cs.surfaceContainerHighest,
        shape: const CircleBorder(),
        elevation: 4,
        child: SizedBox(
          width: diameter,
          height: diameter,
          child: Icon(
            Icons.mic,
            size: diameter * 0.45,
            color: _pttHeld ? cs.onPrimary : cs.onSurfaceVariant,
          ),
        ),
      ),
    );
  }

  Widget _hintsCard(BuildContext context) {
    return Card(
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              _t(
                ar:
                    'للتكلم مع الويب من المحاكي: في infra/livekit أنشئ .env و LIVEKIT_NODE_IP=عنوان IPv4 جهازك (ipconfig)، ثم أعد تشغيل LiveKit.',
                en:
                    'To talk with the web from the emulator: in infra/livekit create .env with LIVEKIT_NODE_IP=<your PC IPv4 from ipconfig>, then restart LiveKit.',
              ),
              style: Theme.of(context).textTheme.bodySmall,
            ),
            const SizedBox(height: 8),
            Text(
              _t(
                ar:
                    'لوحة الويب والسائقون على «الكل» أو «الإدارة» في نفس غرفة الصوت. «سائق» = محادثة مباشرة بين سائقين فقط (ليس عبر الويب).',
                en:
                    'Web console and drivers on All/Ops share one voice room. Driver = driver-to-driver only (not via the web console).',
              ),
              style: Theme.of(context).textTheme.bodySmall,
            ),
            const SizedBox(height: 8),
            Text('API: ${ApiConfig.baseUrl}', style: Theme.of(context).textTheme.bodySmall),
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    if (kIsWeb) {
      return Padding(
        padding: const EdgeInsets.all(16),
        child: Text(
          _t(
            ar: 'PTT على ويب التطبيق غير مدعوم. استخدم تطبيق أندرويد/iOS أو لوحة الويب.',
            en: 'Flutter web PTT is not supported. Use the mobile app or the fleet web console.',
          ),
          textAlign: TextAlign.center,
        ),
      );
    }

    final cs = Theme.of(context).colorScheme;
    final embedded = widget._embedded;

    if (embedded) {
      if (_stripMinimized) {
        return _buildHomeStripMinimized(context);
      }
      return Material(
        color: Colors.white,
        elevation: 8,
        shadowColor: Colors.black26,
        borderRadius: BorderRadius.circular(16),
        child: Padding(
          padding: const EdgeInsets.fromLTRB(12, 10, 12, 10),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                children: [
                  Icon(Icons.campaign_outlined, color: cs.primary, size: 22),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      _t(ar: 'الصوت (LiveKit)', en: 'Voice (LiveKit)'),
                      style: Theme.of(context).textTheme.titleSmall?.copyWith(fontWeight: FontWeight.w600),
                    ),
                  ),
                  IconButton(
                    tooltip: _t(ar: 'تصغير اللوحة', en: 'Minimize panel'),
                    onPressed: () => setState(() => _stripMinimized = true),
                    icon: const Icon(Icons.unfold_less_rounded),
                  ),
                  if (_connected)
                    IconButton(
                      tooltip: _t(ar: 'قطع الاتصال', en: 'Disconnect'),
                      onPressed: () async {
                        await _disconnectRoom();
                        if (mounted) {
                          setState(() => _status = _t(ar: 'غير متصل', en: 'Disconnected'));
                        }
                      },
                      icon: const Icon(Icons.link_off),
                    ),
                ],
              ),
              const SizedBox(height: 8),
              _channelSelector(context),
              const SizedBox(height: 8),
              _peerDriverPicker(context),
              if (_error != null) ...[
                const SizedBox(height: 6),
                Text(_error!, style: TextStyle(color: cs.error, fontSize: 12)),
              ],
              if (_status != null) ...[
                const SizedBox(height: 4),
                Text(_status!, style: Theme.of(context).textTheme.bodySmall),
              ],
              if (!_connected && !_connecting) ...[
                const SizedBox(height: 6),
                FilledButton.tonalIcon(
                  onPressed: _connect,
                  icon: const Icon(Icons.podcasts, size: 20),
                  label: Text(_t(ar: 'اتصل بالقناة', en: 'Join channel')),
                ),
              ],
              if (_connecting) const LinearProgressIndicator(),
              const SizedBox(height: 10),
              Row(
                children: [
                  Expanded(
                    child: Text(
                      _t(ar: 'اضغط مع الاستمرار للتحدث', en: 'Hold to talk'),
                      style: Theme.of(context).textTheme.bodySmall,
                    ),
                  ),
                  Center(child: _pttButton(context, diameter: 88)),
                ],
              ),
            ],
          ),
        ),
      );
    }

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(_t(ar: 'استهداف القناة', en: 'Channel target'), style: Theme.of(context).textTheme.titleMedium),
        if (_connected)
          Align(
            alignment: AlignmentDirectional.centerEnd,
            child: TextButton.icon(
              onPressed: () async {
                await _disconnectRoom();
                if (mounted) {
                  setState(() => _status = _t(ar: 'غير متصل', en: 'Disconnected'));
                }
              },
              icon: const Icon(Icons.link_off),
              label: Text(_t(ar: 'قطع الاتصال', en: 'Disconnect')),
            ),
          ),
        const SizedBox(height: 8),
        _channelSelector(context),
        if (_audience == _PttAudience.peerDriver) ...[
          const SizedBox(height: 16),
          _peerDriverPicker(context),
        ],
        const SizedBox(height: 16),
        _hintsCard(context),
        const SizedBox(height: 24),
        if (_error != null)
          Padding(
            padding: const EdgeInsets.only(bottom: 12),
            child: Text(_error!, style: TextStyle(color: cs.error)),
          ),
        if (_status != null) Text(_status!, style: Theme.of(context).textTheme.bodyLarge),
        FilledButton.icon(
          onPressed: (_connecting || _connected) ? null : _connect,
          icon: const Icon(Icons.podcasts),
          label: Text(_t(ar: 'اتصل بالقناة', en: 'Join channel')),
        ),
        const SizedBox(height: 32),
        Center(child: _pttButton(context, diameter: 160)),
        const SizedBox(height: 12),
        Center(
          child: Text(_t(ar: 'اضغط مع الاستمرار للتحدث', en: 'Hold to talk'), style: Theme.of(context).textTheme.bodyMedium),
        ),
      ],
    );
  }
}
