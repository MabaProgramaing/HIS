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

/// A four-point spacing scale. Every gap in the app is one of these five, which is what stops a
/// screen built on a Tuesday from sitting a pixel off one built on a Monday: there were eight
/// different vertical gaps in use before this existed, and no two screens agreed.
abstract final class Gap {
  /// Between a label and the thing it labels.
  static const xs = 4.0;

  /// Between lines inside one card.
  static const sm = 8.0;

  /// Between cards in a list.
  static const md = 12.0;

  /// Between a screen's edge and its content, and between sections.
  static const lg = 16.0;

  /// Above a section heading, so the grouping reads before the rows do.
  static const xl = 24.0;
}

/// One corner radius and one inner padding for every card in the app. Four radii and three
/// paddings were in use before this, which is the kind of difference nobody can name and everybody
/// can see.
abstract final class Shape {
  static const cardRadius = 14.0;

  /// A tappable square in a grid -- a day on the preferences calendar.
  static const cellRadius = 12.0;

  /// A small filled label sitting inside a card: a count, a minutes badge.
  static const pillRadius = 8.0;
  static const cardPadding = EdgeInsets.all(16);

  /// What a list of cards sits inside. The bottom is deep enough to clear a floating button.
  static const listPadding = EdgeInsets.fromLTRB(Gap.lg, Gap.md, Gap.lg, 96);
}

/// The corner every card in the app is cut to. Named so a card that carries its own fill -- the
/// next shift, the credential warning -- still agrees with the plain ones beside it.
final cardShape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(Shape.cardRadius));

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
