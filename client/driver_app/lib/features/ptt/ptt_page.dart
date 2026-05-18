import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';

import '../../core/api_client.dart';
import '../../core/session_store.dart';
import 'driver_ptt_panel.dart';

/// صفحة كاملة لـ PTT (من القائمة الجانبية). الشاشة الرئيسية تستخدم [DriverPttPanel] مباشرة.
class PttPage extends StatelessWidget {
  const PttPage({super.key, required this.session, required this.api});

  final SessionStore session;
  final ApiClient api;

  bool _isAr(BuildContext context) => Localizations.localeOf(context).languageCode == 'ar';

  String _t(BuildContext context, {required String ar, required String en}) => _isAr(context) ? ar : en;

  @override
  Widget build(BuildContext context) {
    if (kIsWeb) {
      return Scaffold(
        appBar: AppBar(
          title: Text(_t(context, ar: 'زر الصوت', en: 'Push-to-talk')),
        ),
        body: DriverPttPanel(
          session: session,
          api: api,
          variant: DriverPttPanelVariant.fullPage,
        ),
      );
    }

    return Scaffold(
      appBar: AppBar(
        title: Text(_t(context, ar: 'زر الصوت (LiveKit)', en: 'Push-to-talk (LiveKit)')),
      ),
      body: DriverPttPanel(
        session: session,
        api: api,
        variant: DriverPttPanelVariant.fullPage,
      ),
    );
  }
}
