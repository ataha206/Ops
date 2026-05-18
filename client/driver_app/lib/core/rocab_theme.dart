import 'package:flutter/material.dart';

/// Brand colors derived from the ROCAB logo (periwinkle / lavender + black on white).
abstract final class RocabTheme {
  static const String fontFamily = 'ExpoArabic';

  static const Color primaryLight = Color(0xFFA5A6FF);
  static const Color primaryDark = Color(0xFF8E90FF);
  static const Color onDarkText = Color(0xFFFFFFFF);
  static const Color ink = Color(0xFF0D0D0D);
  static const Color surface = Color(0xFFFFFFFF);
  static const Color surfaceDim = Color(0xFFF5F5FF);

  static ThemeData light() {
    final scheme = ColorScheme(
      brightness: Brightness.light,
      primary: primaryDark,
      onPrimary: onDarkText,
      primaryContainer: primaryLight,
      onPrimaryContainer: ink,
      secondary: primaryLight,
      onSecondary: ink,
      secondaryContainer: const Color(0xFFE8E8FF),
      onSecondaryContainer: ink,
      tertiary: primaryDark,
      onTertiary: onDarkText,
      error: const Color(0xFFBA1A1A),
      onError: onDarkText,
      errorContainer: const Color(0xFFFFDAD6),
      onErrorContainer: const Color(0xFF410002),
      surface: surface,
      onSurface: ink,
      onSurfaceVariant: const Color(0xFF49454F),
      outline: const Color(0xFF79747E),
      outlineVariant: const Color(0xFFCAC4D0),
      shadow: Colors.black26,
      scrim: Colors.black54,
      inverseSurface: ink,
      onInverseSurface: surface,
      inversePrimary: primaryLight,
      surfaceTint: primaryDark,
      surfaceContainerHighest: surfaceDim,
    );

    final textTheme = ThemeData(
      useMaterial3: true,
      colorScheme: scheme,
    ).textTheme.apply(
      fontFamily: fontFamily,
      bodyColor: ink,
      displayColor: ink,
    );

    final primaryTextTheme = ThemeData(
      useMaterial3: true,
      colorScheme: scheme,
    ).primaryTextTheme.apply(
      fontFamily: fontFamily,
      bodyColor: onDarkText,
      displayColor: onDarkText,
    );

    return ThemeData(
      useMaterial3: true,
      colorScheme: scheme,
      fontFamily: fontFamily,
      textTheme: textTheme,
      primaryTextTheme: primaryTextTheme,
      scaffoldBackgroundColor: surface,
      appBarTheme: AppBarTheme(
        centerTitle: false,
        elevation: 0,
        backgroundColor: surface,
        foregroundColor: ink,
        surfaceTintColor: Colors.transparent,
        titleTextStyle: TextStyle(
          fontFamily: fontFamily,
          fontSize: 20,
          fontWeight: FontWeight.w600,
          color: ink,
        ),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          backgroundColor: primaryDark,
          foregroundColor: onDarkText,
        ),
      ),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: surfaceDim,
        border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide(color: scheme.outlineVariant),
        ),
        enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide(color: scheme.outlineVariant),
        ),
        focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide(color: primaryDark, width: 2),
        ),
      ),
      cardTheme: CardThemeData(
        elevation: 0,
        color: surface,
        surfaceTintColor: Colors.transparent,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(12),
          side: BorderSide(color: scheme.outlineVariant.withValues(alpha: 0.6)),
        ),
      ),
    );
  }

  static const String logoAsset = 'assets/rocab_logo.png';
}
