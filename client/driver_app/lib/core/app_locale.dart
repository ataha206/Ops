import 'package:flutter/material.dart';

/// Global locale for MaterialApp; toggled from the home drawer (عربي / English).
final ValueNotifier<Locale> appLocaleNotifier =
    ValueNotifier<Locale>(const Locale('ar'));
