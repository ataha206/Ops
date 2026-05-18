import 'dart:io' show Platform;

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:geolocator/geolocator.dart';
import 'package:go_router/go_router.dart';
import 'package:image_picker/image_picker.dart';
import 'package:permission_handler/permission_handler.dart';

import '../../core/api_client.dart';
import '../../core/app_locale.dart';
import '../../core/config.dart';

class TaskDetailPage extends StatefulWidget {
  const TaskDetailPage({super.key, required this.api, required this.jobId});

  final ApiClient api;
  final String jobId;

  @override
  State<TaskDetailPage> createState() => _TaskDetailPageState();
}

class _TaskDetailPageState extends State<TaskDetailPage> {
  late Future<DriverJobDetailDto> _future;
  bool _busy = false;
  final _noteCtrl = TextEditingController();
  final ImagePicker _imagePicker = ImagePicker();

  @override
  void initState() {
    super.initState();
    _future = widget.api.getDriverJobDetail(widget.jobId);
  }

  @override
  void dispose() {
    _noteCtrl.dispose();
    super.dispose();
  }

  bool _isAr() => appLocaleNotifier.value.languageCode == 'ar';

  SnackBar _permissionSnack({
    required String deniedAr,
    required String deniedEn,
  }) {
    return SnackBar(
      content: Text(_isAr() ? deniedAr : deniedEn),
      action: SnackBarAction(
        label: _isAr() ? 'الإعدادات' : 'Settings',
        onPressed: openAppSettings,
      ),
    );
  }

  Future<bool> _ensurePermission(
    Permission permission, {
    required String deniedAr,
    required String deniedEn,
  }) async {
    var status = await permission.status;
    if (status.isGranted) return true;
    if (status.isLimited) return true;

    status = await permission.request();
    if (status.isGranted || status.isLimited) return true;

    if (mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        _permissionSnack(deniedAr: deniedAr, deniedEn: deniedEn),
      );
    }
    return false;
  }

  /// Android: photos first, then legacy storage when needed.
  Future<bool> _ensureAndroidGalleryImage() async {
    var status = await Permission.photos.status;
    if (status.isGranted) return true;
    status = await Permission.photos.request();
    if (status.isGranted) return true;

    if (await Permission.storage.isGranted) return true;
    final st = await Permission.storage.request();
    if (st.isGranted) return true;

    if (mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        _permissionSnack(
          deniedAr:
              'يلزم السماح بالوصول إلى الصور أو التخزين لاختيار صورة من المعرض.',
          deniedEn:
              'Allow photos or storage access to pick an image from the gallery.',
        ),
      );
    }
    return false;
  }

  Future<bool> _ensureAndroidGalleryVideo() async {
    var status = await Permission.videos.status;
    if (status.isGranted) return true;
    status = await Permission.videos.request();
    if (status.isGranted) return true;

    status = await Permission.photos.status;
    if (status.isGranted) return true;
    status = await Permission.photos.request();
    if (status.isGranted) return true;

    if (mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        _permissionSnack(
          deniedAr:
              'يلزم السماح بالوصول إلى الفيديو أو الصور لاختيار فيديو من المعرض.',
          deniedEn:
              'Allow access to videos or photos to pick a video from the gallery.',
        ),
      );
    }
    return false;
  }

  Future<({double? lat, double? lng})> _gps({bool showSettingsHint = false}) async {
    try {
      if (!await Geolocator.isLocationServiceEnabled()) {
        if (showSettingsHint && mounted) {
          ScaffoldMessenger.of(context).showSnackBar(
            SnackBar(
              content: Text(
                _isAr()
                    ? 'فعّل خدمات الموقع GPS لتسجيل الإحداثيات مع المهمة.'
                    : 'Turn on location services to attach GPS to this action.',
              ),
              action: SnackBarAction(
                label: _isAr() ? 'الإعدادات' : 'Settings',
                onPressed: Geolocator.openLocationSettings,
              ),
            ),
          );
        }
        return (lat: null, lng: null);
      }
      var perm = await Geolocator.checkPermission();
      if (perm == LocationPermission.denied) {
        perm = await Geolocator.requestPermission();
      }
      if (perm == LocationPermission.denied) {
        if (showSettingsHint && mounted) {
          ScaffoldMessenger.of(context).showSnackBar(
            SnackBar(
              content: Text(
                _isAr()
                    ? 'يلزم السماح بالموقع أثناء الاستخدام لتسجيل الإحداثيات.'
                    : 'Allow location access to record coordinates.',
              ),
              action: SnackBarAction(
                label: _isAr() ? 'الإعدادات' : 'Settings',
                onPressed: Geolocator.openAppSettings,
              ),
            ),
          );
        }
        return (lat: null, lng: null);
      }
      if (perm == LocationPermission.deniedForever) {
        if (showSettingsHint && mounted) {
          ScaffoldMessenger.of(context).showSnackBar(
            SnackBar(
              content: Text(
                _isAr()
                    ? 'تم رفض الموقع بشكل دائم. فعّله من إعدادات التطبيق.'
                    : 'Location was permanently denied. Enable it in app settings.',
              ),
              action: SnackBarAction(
                label: _isAr() ? 'الإعدادات' : 'Settings',
                onPressed: Geolocator.openAppSettings,
              ),
            ),
          );
        }
        return (lat: null, lng: null);
      }
      final pos = await Geolocator.getCurrentPosition();
      return (lat: pos.latitude, lng: pos.longitude);
    } catch (_) {
      return (lat: null, lng: null);
    }
  }
  String _statusLabel(int s) {
    if (_isAr()) {
      return switch (s) {
        0 => 'قيد الانتظار',
        1 => 'جاري التنفيذ',
        2 => 'مكتمل',
        3 => 'ملغى',
        _ => '$s',
      };
    }
    return switch (s) {
      0 => 'Pending',
      1 => 'In progress',
      2 => 'Completed',
      3 => 'Cancelled',
      _ => '$s',
    };
  }

  String? _fullMediaUrl(String? u) {
    if (u == null || u.isEmpty) return null;
    if (u.startsWith('http')) return u;
    return '${ApiConfig.baseUrl}$u';
  }

  Future<bool> _ensurePickerPermissions(ImageSource source, bool image) async {
    if (!Platform.isAndroid && !Platform.isIOS) return true;

    if (source == ImageSource.camera) {
      if (!await _ensurePermission(
        Permission.camera,
        deniedAr: 'يلزم السماح بالكاميرا لالتقاط صورة أو فيديو.',
        deniedEn: 'Allow camera access to take a photo or video.',
      )) {
        return false;
      }
      if (!image) {
        return _ensurePermission(
          Permission.microphone,
          deniedAr: 'يلزم السماح بالميكروفون لتسجيل فيديو بالكاميرا.',
          deniedEn: 'Allow microphone access to record video with the camera.',
        );
      }
      return true;
    }

    if (Platform.isIOS) {
      return _ensurePermission(
        Permission.photos,
        deniedAr: 'يلزم السماح بالوصول إلى الصور لاختيار ملف من المعرض.',
        deniedEn: 'Allow photo library access to pick from the gallery.',
      );
    }

    if (image) {
      return _ensureAndroidGalleryImage();
    }
    return _ensureAndroidGalleryVideo();
  }
  void _showPickerChannelError() {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          _isAr()
              ? 'فشل الاتصال بمكوّن اختيار الملفات. أزل التطبيق من الجهاز، ثم نفّذ flutter clean وأعد التشغيل بالكامل (بدون Hot Reload فقط).'
              : 'Image picker failed to connect to native code. Uninstall the app, run flutter clean, then do a full reinstall (not hot reload only).',
        ),
      ),
    );
  }

  Future<void> _setStatus(int status) async {
    setState(() => _busy = true);
    try {
      final g = await _gps(showSettingsHint: true);
      final updated = await widget.api.patchDriverJobStatus(
        jobId: widget.jobId,
        status: status,
        latitude: g.lat,
        longitude: g.lng,
      );
      if (updated.status == 2 || updated.status == 3) {
        if (mounted) context.pop(true);
        return;
      }
      final f = widget.api.getDriverJobDetail(widget.jobId);
      setState(() {
        _future = f;
      });
      await f;
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('$e')));
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _submitNote() async {
    final t = _noteCtrl.text.trim();
    if (t.isEmpty) return;
    setState(() => _busy = true);
    try {
      final g = await _gps(showSettingsHint: true);
      await widget.api.postDriverJobNote(
        jobId: widget.jobId,
        text: t,
        latitude: g.lat,
        longitude: g.lng,
      );
      _noteCtrl.clear();
      final f = widget.api.getDriverJobDetail(widget.jobId);
      setState(() {
        _future = f;
      });
      await f;
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('$e')));
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _pickMedia(ImageSource source, {required bool image}) async {
    setState(() => _busy = true);
    try {
      final allowed = await _ensurePickerPermissions(source, image);
      if (!allowed) return;

      // Avoid calling native picker in the same stack frame as setState/button handler.
      await Future<void>.delayed(Duration.zero);

      final XFile? file = image
          ? await _imagePicker.pickImage(source: source, imageQuality: 85)
          : await _imagePicker.pickVideo(
              source: source,
              maxDuration: const Duration(minutes: 5),
            );
      if (file == null) return;
      final g = await _gps(showSettingsHint: true);
      await widget.api.postDriverJobMedia(
        jobId: widget.jobId,
        filePath: file.path,
        filename: file.name,
        latitude: g.lat,
        longitude: g.lng,
      );
      final f = widget.api.getDriverJobDetail(widget.jobId);
      setState(() {
        _future = f;
      });
      await f;
    } on PlatformException catch (e) {
      if (e.code == 'channel-error') {
        _showPickerChannelError();
      } else if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('$e')));
      }
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('$e')));
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Widget _activityTile(BuildContext context, FleetJobActivityDto a) {
    final prev = a.previousStatus;
    final next = a.newStatus;
    final lines = <String>[
      a.occurredAtUtc.toLocal().toString(),
      switch (a.type) {
        0 =>
          '${_isAr() ? 'الحالة' : 'Status'}: ${prev != null ? _statusLabel(prev) : '?'} → ${next != null ? _statusLabel(next) : '?'}',
        1 => _isAr() ? 'ملاحظة' : 'Note',
        2 => _isAr() ? 'وسائط' : 'Media',
        _ => '${a.type}',
      },
    ];
    if (a.noteText != null && a.noteText!.isNotEmpty) lines.add(a.noteText!);
    if (a.latitude != null && a.longitude != null) {
      lines.add(
        'GPS: ${a.latitude!.toStringAsFixed(5)}, ${a.longitude!.toStringAsFixed(5)}',
      );
    }
    final media = _fullMediaUrl(a.mediaUrl);
    final mime = (a.mediaMimeType ?? '').toLowerCase();
    return Card(
      margin: const EdgeInsets.only(bottom: 10),
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            ...lines.map(
              (s) => Padding(
                padding: const EdgeInsets.only(bottom: 4),
                child: Text(s, style: Theme.of(context).textTheme.bodyMedium),
              ),
            ),
            if (media != null && mime.startsWith('image'))
              Padding(
                padding: const EdgeInsets.only(top: 8),
                child: Image.network(media, height: 160, fit: BoxFit.cover),
              ),
            if (media != null && !mime.startsWith('image'))
              Padding(
                padding: const EdgeInsets.only(top: 8),
                child: SelectableText(
                  media,
                  style: TextStyle(color: Theme.of(context).colorScheme.primary),
                ),
              ),
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final title = _isAr() ? 'تفاصيل المهمة' : 'Job detail';
    return ListenableBuilder(
      listenable: appLocaleNotifier,
      builder: (context, _) {
        return Scaffold(
          appBar: AppBar(title: Text(title)),
          body: FutureBuilder<DriverJobDetailDto>(
            future: _future,
            builder: (context, snap) {
              if (snap.hasError) {
                return ListView(
                  children: [
                    Padding(
                      padding: const EdgeInsets.all(24),
                      child: Text('${snap.error}'),
                    ),
                  ],
                );
              }
              if (!snap.hasData) {
                return const Center(child: CircularProgressIndicator());
              }
              final d = snap.data!;
              final job = d.job;
              return RefreshIndicator(
                onRefresh: () async {
                  final f = widget.api.getDriverJobDetail(widget.jobId);
                  setState(() {
                    _future = f;
                  });
                  await f;
                },
                child: ListView(
                  padding: const EdgeInsets.all(16),
                  children: [
                    Text(
                      job.title,
                      style: Theme.of(context).textTheme.titleLarge,
                    ),
                    const SizedBox(height: 8),
                    Text(
                      '${_isAr() ? 'الحالة' : 'Status'}: ${_statusLabel(job.status)}',
                    ),
                    if (job.scheduledAtUtc != null)
                      Text(
                        '${_isAr() ? 'مجدول' : 'Scheduled'}: ${job.scheduledAtUtc}',
                      ),
                    if (job.deadlineAtUtc != null)
                      Text(
                        '${_isAr() ? 'التسليم' : 'Deadline'}: ${job.deadlineAtUtc}',
                      ),
                    const SizedBox(height: 16),
                    Text(
                      _isAr() ? 'تغيير الحالة' : 'Change status',
                      style: Theme.of(context).textTheme.titleMedium,
                    ),
                    const SizedBox(height: 8),
                    Wrap(
                      spacing: 8,
                      runSpacing: 8,
                      children: [
                        for (final opt in [0, 1, 2, 3])
                          if (opt != job.status)
                            OutlinedButton(
                              onPressed: _busy ? null : () => _setStatus(opt),
                              child: Text(_statusLabel(opt)),
                            ),
                      ],
                    ),
                    const SizedBox(height: 24),
                    Text(
                      _isAr() ? 'إضافة ملاحظة' : 'Add note',
                      style: Theme.of(context).textTheme.titleMedium,
                    ),
                    const SizedBox(height: 8),
                    TextField(
                      controller: _noteCtrl,
                      maxLines: 3,
                      decoration: InputDecoration(
                        border: const OutlineInputBorder(),
                        hintText: _isAr() ? 'اكتب هنا…' : 'Type here…',
                      ),
                    ),
                    const SizedBox(height: 8),
                    FilledButton(
                      onPressed: _busy ? null : _submitNote,
                      child: Text(_isAr() ? 'حفظ الملاحظة' : 'Save note'),
                    ),
                    const SizedBox(height: 24),
                    Text(
                      _isAr() ? 'مرفق صورة أو فيديو' : 'Attach photo or video',
                      style: Theme.of(context).textTheme.titleMedium,
                    ),
                    const SizedBox(height: 8),
                    Wrap(
                      spacing: 8,
                      runSpacing: 8,
                      children: [
                        OutlinedButton(
                          onPressed: _busy
                              ? null
                              : () => _pickMedia(ImageSource.gallery, image: true),
                          child: Text(_isAr() ? 'معرض (صورة)' : 'Gallery (photo)'),
                        ),
                        OutlinedButton(
                          onPressed: _busy
                              ? null
                              : () => _pickMedia(ImageSource.camera, image: true),
                          child: Text(_isAr() ? 'كاميرا (صورة)' : 'Camera (photo)'),
                        ),
                        OutlinedButton(
                          onPressed: _busy
                              ? null
                              : () => _pickMedia(ImageSource.gallery, image: false),
                          child: Text(_isAr() ? 'معرض (فيديو)' : 'Gallery (video)'),
                        ),
                        OutlinedButton(
                          onPressed: _busy
                              ? null
                              : () => _pickMedia(ImageSource.camera, image: false),
                          child: Text(_isAr() ? 'كاميرا (فيديو)' : 'Camera (video)'),
                        ),
                      ],
                    ),
                    const SizedBox(height: 24),
                    Text(
                      _isAr() ? 'سجل النشاط' : 'Activity log',
                      style: Theme.of(context).textTheme.titleMedium,
                    ),
                    const SizedBox(height: 8),
                    ...d.activities.map((a) => _activityTile(context, a)),
                  ],
                ),
              );
            },
          ),
        );
      },
    );
  }
}
