import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../../core/api_client.dart';

class IncidentsPage extends StatefulWidget {
  const IncidentsPage({super.key, required this.api});

  final ApiClient api;

  @override
  State<IncidentsPage> createState() => _IncidentsPageState();
}

class _IncidentsPageState extends State<IncidentsPage> {
  late Future<List<IncidentDto>> _future;

  @override
  void initState() {
    super.initState();
    _future = widget.api.listIncidents();
  }

  String _fmt(DateTime d) => DateFormat.yMMMd().add_jm().format(d.toLocal());

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Incidents')),
      body: RefreshIndicator(
        onRefresh: () async {
          setState(() {
            _future = widget.api.listIncidents();
          });
          await _future;
        },
        child: FutureBuilder(
          future: _future,
          builder: (context, snap) {
            if (snap.hasError) {
              return ListView(children: [Text('${snap.error}')]);
            }
            if (!snap.hasData) {
              return const Center(child: CircularProgressIndicator());
            }
            final items = snap.data!;
            if (items.isEmpty) {
              return ListView(children: const [SizedBox(height: 96), Center(child: Text('No incidents.'))]);
            }
            return ListView.separated(
              itemCount: items.length,
              separatorBuilder: (_, __) => const Divider(height: 1),
              itemBuilder: (context, i) {
                final x = items[i];
                return ListTile(
                  title: Text(x.title),
                  subtitle: Text(
                    '${_fmt(x.occurredAtUtc)} · severity ${x.severity}\n${x.description ?? ''}',
                  ),
                  isThreeLine: x.description != null && x.description!.isNotEmpty,
                );
              },
            );
          },
        ),
      ),
    );
  }
}
