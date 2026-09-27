import 'package:flutter/material.dart';

/// Material 3 from a single seed, the way CuraTrack's app builds its theme. The
/// seed is the accent the HR designs are drawn in; everything else -- containers,
/// outlines, the dark scheme -- is derived rather than hand-picked.
const seedColor = Color(0xFF1F5E5B);

/// The designs name three states and the fill/ink pair each uses. They are taken literally rather
/// than approximated from the generated scheme, whose primaryContainer for this seed is a far
/// brighter cyan than anything the designs draw.
const shiftFill = Color(0xFFD3E5E3);
const shiftInk = Color(0xFF12403E);

/// Amber is "this is about to become a problem"; red is reserved for "you are blocked right now".
/// A licence with days left on it is the former.
const warningFill = Color(0xFFFCEFD6);
const warningInk = Color(0xFF7A4A0F);

/// "I cannot work this day" is the designs' blocking state, so it takes the blocking pair.
const unavailableFill = Color(0xFFF9DEDC);
const unavailableInk = Color(0xFF7F1D14);

ThemeData buildTheme(Brightness brightness) {
  final scheme = ColorScheme.fromSeed(
    seedColor: seedColor,
    brightness: brightness,
  );

  return ThemeData(
    colorScheme: scheme,
    scaffoldBackgroundColor: brightness == Brightness.light
        ? const Color(0xFFFCFBF8)
        : scheme.surface,
    inputDecorationTheme: const InputDecorationTheme(
      border: OutlineInputBorder(),
      filled: true,
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size.fromHeight(52),
        shape: const StadiumBorder(),
        textStyle: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700),
      ),
    ),
  );
}
