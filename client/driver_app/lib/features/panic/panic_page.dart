import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';

/// Emergency UX shell — replace with backend alert + optional tel: / SMS deep links.
class PanicPage extends StatefulWidget {
  const PanicPage({super.key});

  @override
  State<PanicPage> createState() => _PanicPageState();
}

class _PanicPageState extends State<PanicPage> {
  bool _armed = false;

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    return Scaffold(
      appBar: AppBar(title: const Text('Panic')),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(
              'Use only in a real emergency. Hook this button to your operations center '
              '(REST event, WebSocket, Twilio, etc.).',
              style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                    color: cs.onSurfaceVariant,
                  ),
            ),
            const SizedBox(height: 24),
            SwitchListTile(
              title: const Text('Arm panic button'),
              subtitle: const Text('Requires two steps to reduce accidental taps.'),
              value: _armed,
              onChanged: (v) => setState(() => _armed = v),
            ),
            const Spacer(),
            FilledButton.tonal(
              style: FilledButton.styleFrom(
                backgroundColor: cs.error,
                foregroundColor: cs.onError,
                padding: const EdgeInsets.symmetric(vertical: 20),
              ),
              onPressed: _armed
                  ? () async {
                      final ok = await showDialog<bool>(
                        context: context,
                        builder: (ctx) => AlertDialog(
                          title: const Text('Send panic signal?'),
                          content: const Text('This will notify your fleet operator (once wired).'),
                          actions: [
                            TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Cancel')),
                            FilledButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Confirm')),
                          ],
                        ),
                      );
                      if (ok == true && context.mounted) {
                        ScaffoldMessenger.of(context).showSnackBar(
                          const SnackBar(content: Text('Panic event placeholder — connect API next.')),
                        );
                      }
                    }
                  : null,
              child: const Text('PANIC', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
            ),
            const SizedBox(height: 16),
            OutlinedButton.icon(
              onPressed: () async {
                final uri = Uri(scheme: 'tel', path: '112');
                await launchUrl(uri);
              },
              icon: const Icon(Icons.phone_in_talk_outlined),
              label: const Text('Dial emergency (device)'),
            ),
          ],
        ),
      ),
    );
  }
}
