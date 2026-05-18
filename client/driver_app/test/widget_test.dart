import 'package:flutter_test/flutter_test.dart';

import 'package:fleet_driver/app.dart';
import 'package:fleet_driver/core/session_store.dart';

void main() {
  testWidgets('Login screen shows Driver title', (WidgetTester tester) async {
    final session = SessionStore();
    await session.init();
    await tester.pumpWidget(FleetDriverApp(session: session));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 100));

    expect(find.text('Driver'), findsOneWidget);
  });
}
