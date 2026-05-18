import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../core/api_client.dart';
import '../../core/app_locale.dart';

class TasksPage extends StatefulWidget {
  const TasksPage({super.key, required this.api});

  final ApiClient api;

  @override
  State<TasksPage> createState() => _TasksPageState();
}

class _TasksPageState extends State<TasksPage> {
  late Future<List<FleetJobDto>> _future;

  static String _statusLabelAr(int s) => switch (s) {
        0 => 'قيد الانتظار',
        1 => 'جاري التنفيذ',
        2 => 'مكتمل',
        3 => 'ملغى',
        _ => '$s',
      };

  static String _statusLabelEn(int s) => switch (s) {
        0 => 'Pending',
        1 => 'In progress',
        2 => 'Completed',
        3 => 'Cancelled',
        _ => '$s',
      };

  @override
  void initState() {
    super.initState();
    _future = widget.api.listJobs();
  }

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: appLocaleNotifier,
      builder: (context, _) {
        final ar = appLocaleNotifier.value.languageCode == 'ar';
        return Scaffold(
          appBar: AppBar(title: Text(ar ? 'مهامي' : 'My tasks')),
          body: RefreshIndicator(
            onRefresh: () async {
              setState(() {
                _future = widget.api.listJobs();
              });
              await _future;
            },
            child: FutureBuilder<List<FleetJobDto>>(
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
                final jobs = snap.data!;
                if (jobs.isEmpty) {
                  return ListView(
                    children: [
                      const SizedBox(height: 120),
                      Center(
                        child: Text(ar ? 'لا توجد مهام نشطة.' : 'No active jobs.'),
                      ),
                    ],
                  );
                }
                return ListView.separated(
                  itemCount: jobs.length,
                  separatorBuilder: (_, __) => const Divider(height: 1),
                  itemBuilder: (context, i) {
                    final j = jobs[i];
                    return ListTile(
                      title: Text(j.title),
                      subtitle: Text(
                        [
                          if (j.scheduledAtUtc != null)
                            '${ar ? 'مجدول: ' : 'Scheduled: '}${j.scheduledAtUtc}',
                          if (j.deadlineAtUtc != null)
                            '${ar ? 'التسليم: ' : 'Deadline: '}${j.deadlineAtUtc}',
                          ar
                              ? 'الحالة: ${_statusLabelAr(j.status)}'
                              : 'Status: ${_statusLabelEn(j.status)}',
                        ].join(' · '),
                      ),
                      onTap: () async {
                        await context.push<bool>('/home/tasks/${j.id}');
                        if (context.mounted) {
                          setState(() {
                            _future = widget.api.listJobs();
                          });
                          await _future;
                        }
                      },
                    );
                  },
                );
              },
            ),
          ),
        );
      },
    );
  }
}
