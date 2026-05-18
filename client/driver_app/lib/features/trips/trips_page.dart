import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../../core/api_client.dart';

class TripsPage extends StatefulWidget {
  const TripsPage({super.key, required this.api});

  final ApiClient api;

  @override
  State<TripsPage> createState() => _TripsPageState();
}

class _TripsPageState extends State<TripsPage> {
  DateTime _from = DateTime.now().subtract(const Duration(days: 7));
  DateTime _to = DateTime.now();
  List<TripRowDto>? _trips;
  Object? _error;
  bool _loadingTrips = false;

  Future<void> _loadTrips() async {
    setState(() {
      _loadingTrips = true;
      _error = null;
      _trips = null;
    });
    try {
      final list = await widget.api.listDriverTrips(
        fromUtc: _from.toUtc(),
        toUtc: _to.toUtc(),
      );
      setState(() {
        _trips = list;
        _loadingTrips = false;
      });
    } catch (e) {
      setState(() {
        _error = e;
        _loadingTrips = false;
      });
    }
  }

  String _fmt(DateTime d) => DateFormat.yMMMd().add_jm().format(d.toLocal());

  String _dur(int seconds) {
    if (seconds < 3600) return '${seconds ~/ 60} min';
    final h = seconds ~/ 3600;
    final m = (seconds % 3600) ~/ 60;
    return '${h}h ${m}m';
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Trip history')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          if (_error != null) Text('$_error'),
          ListTile(
            contentPadding: EdgeInsets.zero,
            title: const Text('From (local)'),
            subtitle: Text(_fmt(_from)),
            trailing: IconButton(
              icon: const Icon(Icons.edit_calendar_outlined),
              onPressed: () async {
                final d = await showDatePicker(
                  context: context,
                  initialDate: _from,
                  firstDate: DateTime.now().subtract(const Duration(days: 365)),
                  lastDate: _to,
                );
                if (d == null || !context.mounted) return;
                final t = await showTimePicker(
                  context: context,
                  initialTime: TimeOfDay.fromDateTime(_from),
                );
                if (t == null || !context.mounted) return;
                setState(() {
                  _from = DateTime(d.year, d.month, d.day, t.hour, t.minute);
                });
              },
            ),
          ),
          ListTile(
            contentPadding: EdgeInsets.zero,
            title: const Text('To (local)'),
            subtitle: Text(_fmt(_to)),
            trailing: IconButton(
              icon: const Icon(Icons.edit_calendar_outlined),
              onPressed: () async {
                final d = await showDatePicker(
                  context: context,
                  initialDate: _to,
                  firstDate: _from,
                  lastDate: DateTime.now().add(const Duration(days: 1)),
                );
                if (d == null || !context.mounted) return;
                final t = await showTimePicker(
                  context: context,
                  initialTime: TimeOfDay.fromDateTime(_to),
                );
                if (t == null || !context.mounted) return;
                setState(() {
                  _to = DateTime(d.year, d.month, d.day, t.hour, t.minute);
                });
              },
            ),
          ),
          FilledButton(
            onPressed: _loadingTrips ? null : _loadTrips,
            child: _loadingTrips
                ? const SizedBox(
                    height: 22,
                    width: 22,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  )
                : const Text('Load trips'),
          ),
          if (_trips != null) ...[
            const SizedBox(height: 16),
            Text('${_trips!.length} trips',
                style: Theme.of(context).textTheme.titleSmall),
            ..._trips!.map(
              (t) => Card(
                child: ListTile(
                  title: Text(t.plateNumber),
                  subtitle: Text(
                    '${_fmt(t.startedAtUtc)} → ${_fmt(t.endedAtUtc)}\n'
                    '${t.distanceKm.toStringAsFixed(1)} km · ${_dur(t.durationSeconds)}',
                  ),
                  isThreeLine: true,
                ),
              ),
            ),
          ],
        ],
      ),
    );
  }
}
