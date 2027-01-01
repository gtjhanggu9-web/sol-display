import 'package:flutter/foundation.dart';
import 'package:material_ui/material_ui.dart';

/// Sol Display's colours: a deep lake, the sun that crosses it, and plain paper or night around them.
abstract final class Sol {
  static const lake = Color(0xFF0C3B47);
  static const lakeDeep = Color(0xFF07262F);
  static const lakeLift = Color(0xFF17586A);
  static const sun = Color(0xFFFFB238);
  static const onSun = Color(0xFF2B1A00);
  static const onLake = Color(0xFFF4FAFA);
  static const onLakeQuiet = Color(0xFFA9C8CE);

  static ThemeData theme(Brightness b, {String? fontFamily}) {
    final dark = b == Brightness.dark;
    final ink = dark ? const Color(0xFFEAF2F3) : const Color(0xFF0B2229);
    final page = dark ? const Color(0xFF0A1519) : Colors.white;
    final scheme = ColorScheme(
      brightness: b,
      primary: dark ? sun : const Color(0xFF0F6275),
      onPrimary: dark ? onSun : Colors.white,
      secondary: sun,
      onSecondary: onSun,
      error: dark ? const Color(0xFFFF9C8A) : const Color(0xFFB3361F),
      onError: dark ? const Color(0xFF3A0D04) : Colors.white,
      surface: page,
      onSurface: ink,
      onSurfaceVariant: dark ? const Color(0xFF9DB2B7) : const Color(0xFF51666C),
      surfaceContainerLow: dark ? const Color(0xFF101E23) : const Color(0xFFF1F5F5),
      surfaceContainer: dark ? const Color(0xFF14252B) : const Color(0xFFE9EFF0),
      surfaceContainerHigh: dark ? const Color(0xFF1A2E35) : const Color(0xFFDFE8E9),
      outline: dark ? const Color(0xFF607880) : const Color(0xFF7B8F95),
      outlineVariant: dark ? const Color(0xFF22373E) : const Color(0xFFDCE5E6),
    );
    // iOS cuts off the end of a line whose letters are pulled together.
    final tight = defaultTargetPlatform != TargetPlatform.iOS;
    TextStyle s(double size, FontWeight w, double height, [double tracking = 0]) =>
        TextStyle(fontSize: size, fontWeight: w, height: height, letterSpacing: tight ? tracking : 0, color: ink);
    return ThemeData(
      colorScheme: scheme,
      fontFamily: fontFamily,
      scaffoldBackgroundColor: page,
      splashFactory: InkRipple.splashFactory,
      textTheme: TextTheme(
        displaySmall: s(32, FontWeight.w700, 1.2, -0.8),
        headlineSmall: s(24, FontWeight.w700, 1.25, -0.5),
        titleLarge: s(20, FontWeight.w700, 1.3, -0.3),
        titleMedium: s(16, FontWeight.w600, 1.35, -0.1),
        bodyLarge: s(16, FontWeight.w400, 1.5),
        bodyMedium: s(14, FontWeight.w400, 1.5),
        labelLarge: s(16, FontWeight.w600, 1.2),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          backgroundColor: sun,
          foregroundColor: onSun,
          disabledBackgroundColor: scheme.surfaceContainerHigh,
          disabledForegroundColor: scheme.onSurfaceVariant,
          minimumSize: const Size(64, 54),
          padding: const EdgeInsets.symmetric(horizontal: 24),
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
          textStyle: TextStyle(fontFamily: fontFamily, fontSize: 16, fontWeight: FontWeight.w700),
        ),
      ),
      textButtonTheme: TextButtonThemeData(
        style: TextButton.styleFrom(
          foregroundColor: scheme.primary,
          minimumSize: const Size(48, 48),
          textStyle: TextStyle(fontFamily: fontFamily, fontSize: 15, fontWeight: FontWeight.w600),
        ),
      ),
      inputDecorationTheme: InputDecorationThemeData(
        filled: true,
        fillColor: scheme.surfaceContainerLow,
        contentPadding: const EdgeInsets.symmetric(horizontal: 18, vertical: 18),
        border: OutlineInputBorder(borderRadius: BorderRadius.circular(16), borderSide: BorderSide.none),
        focusedBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(16),
            borderSide: BorderSide(color: scheme.primary, width: 2)),
      ),
      switchTheme: SwitchThemeData(
        thumbColor: WidgetStateProperty.resolveWith(
            (st) => st.contains(WidgetState.selected) ? Colors.white : scheme.outline),
        trackColor: WidgetStateProperty.resolveWith((st) =>
            st.contains(WidgetState.selected) ? const Color(0xFF16809A) : scheme.surfaceContainerHigh),
        trackOutlineColor: const WidgetStatePropertyAll(Colors.transparent),
      ),
    );
  }
}
