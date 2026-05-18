import 'package:flutter/material.dart';

/// Placeholder until vehicle inspection / DVIR models exist in the API.
class InspectionsPage extends StatelessWidget {
  const InspectionsPage({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Inspections')),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Text(
          'Structured vehicle inspections (checklists, photos, defects) need backend endpoints '
          'and storage. This screen will submit inspections and show history.',
          style: Theme.of(context).textTheme.bodyLarge?.copyWith(
                color: Theme.of(context).colorScheme.onSurfaceVariant,
              ),
        ),
      ),
    );
  }
}
