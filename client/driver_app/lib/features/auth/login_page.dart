import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../core/api_client.dart';
import '../../core/app_locale.dart';
import '../../core/config.dart';
import '../../core/rocab_theme.dart';
import '../../core/session_store.dart';

class LoginPage extends StatefulWidget {
  const LoginPage({super.key, required this.session, required this.api});

  final SessionStore session;
  final ApiClient api;

  @override
  State<LoginPage> createState() => _LoginPageState();
}

class _LoginPageState extends State<LoginPage> {
  final _email = TextEditingController();
  final _password = TextEditingController();
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final r = await widget.api.login(
        _email.text.trim(),
        _password.text,
      );
      if (r.tenantId != null &&
          r.tenantId!.isNotEmpty &&
          (r.driverId == null || r.driverId!.isEmpty) &&
          (r.personId == null || r.personId!.isEmpty)) {
        setState(() => _error =
            'This account is not linked for the mobile app. Ask your administrator to assign a person and/or a fleet driver to your user.');
        return;
      }
      await widget.session.persist(
        accessToken: r.accessToken,
        tenantId: r.tenantId,
        driverId: r.driverId,
        personId: r.personId,
        expiresAtUtc: r.expiresAtUtc.toIso8601String(),
      );
      if (mounted) context.go('/home');
    } catch (e) {
      setState(() => _error = _loginErrorMessage(e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  bool get _isAr => appLocaleNotifier.value.languageCode == 'ar';

  String _loginErrorMessage(Object e) {
    if (e is DioException) {
      final code = e.response?.statusCode;
      if (code == 401) {
        return _isAr
            ? 'البريد أو كلمة المرور غير صحيحة، أو الحساب غير نشط.'
            : 'Invalid email or password, or account is not active.';
      }
      if (e.type == DioExceptionType.connectionTimeout ||
          e.type == DioExceptionType.receiveTimeout ||
          e.type == DioExceptionType.sendTimeout) {
        return _isAr
            ? 'انتهت مهلة الاتصال. تحقق من تشغيل الـ API والشبكة.'
            : 'Connection timed out. Check that the API is running and reachable.';
      }
      if (e.type == DioExceptionType.connectionError) {
        return _isAr
            ? 'تعذر الاتصال بالخادم. راجع عنوان API في الإعدادات.'
            : 'Could not reach the server. Check API_BASE / network.';
      }
    }
    return e.toString();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        child: LayoutBuilder(
          builder: (context, constraints) {
            return SingleChildScrollView(
              padding: const EdgeInsets.all(24),
              child: ConstrainedBox(
                constraints: BoxConstraints(minHeight: constraints.maxHeight),
                child: Center(
                  child: ConstrainedBox(
                    constraints: const BoxConstraints(maxWidth: 400),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        Image.asset(
                          RocabTheme.logoAsset,
                          height: 120,
                          fit: BoxFit.contain,
                        ),
                        const SizedBox(height: 24),
                        Text(
                          'Driver',
                          textAlign: TextAlign.center,
                          style:
                              Theme.of(context).textTheme.headlineSmall?.copyWith(
                                    fontWeight: FontWeight.w700,
                                    color: RocabTheme.ink,
                                  ),
                        ),
                        const SizedBox(height: 8),
                        Text(
                          'Sign in with your fleet account.',
                          style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                                color: Theme.of(context)
                                    .colorScheme
                                    .onSurfaceVariant,
                              ),
                        ),
                        const SizedBox(height: 32),
                        TextField(
                          controller: _email,
                          decoration: const InputDecoration(
                            border: OutlineInputBorder(),
                            labelText: 'Email',
                          ),
                          keyboardType: TextInputType.emailAddress,
                          autofillHints: const [AutofillHints.username],
                        ),
                        const SizedBox(height: 16),
                        TextField(
                          controller: _password,
                          decoration: const InputDecoration(
                            border: OutlineInputBorder(),
                            labelText: 'Password',
                          ),
                          obscureText: true,
                          autofillHints: const [AutofillHints.password],
                          onSubmitted: (_) => _busy ? null : _submit(),
                        ),
                        if (_error != null) ...[
                          const SizedBox(height: 16),
                          Text(
                            _error!,
                            style: TextStyle(
                              color: Theme.of(context).colorScheme.error,
                            ),
                          ),
                        ],
                        const SizedBox(height: 24),
                        if (kDebugMode)
                          Padding(
                            padding: const EdgeInsets.only(bottom: 8),
                            child: Text(
                              'API: ${ApiConfig.baseUrl}',
                              textAlign: TextAlign.center,
                              style: Theme.of(context)
                                  .textTheme
                                  .bodySmall
                                  ?.copyWith(
                                    fontFamily: 'monospace',
                                    color: Theme.of(context)
                                        .colorScheme
                                        .onSurfaceVariant,
                                  ),
                            ),
                          ),
                        FilledButton(
                          onPressed: _busy ? null : _submit,
                          child: _busy
                              ? const SizedBox(
                                  height: 22,
                                  width: 22,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                  ),
                                )
                              : const Text('Sign in'),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
            );
          },
        ),
      ),
    );
  }
}
