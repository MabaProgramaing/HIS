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
  static const cardRadius = 16.0;

  /// The top corners of a bottom sheet and the corners of a dialog: larger than a card's, so a
  /// surface laid over the page reads as over it rather than another card in the list.
  static const sheetRadius = 24.0;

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

const fontFamily = 'IBMPlexSansArabic';

/// The lift under a card. Barely there: enough that a white card separates from the warm page
/// without the hairline having to do it alone, not so much that an amber outline stops being the
/// thing that stands out.
List<BoxShadow> cardShadow(Brightness brightness) => brightness == Brightness.light
    ? const [BoxShadow(color: Color(0x0F12403E), blurRadius: 12, offset: Offset(0, 2))]
    : const [];

ThemeData buildTheme(Brightness brightness) {
  final light = brightness == Brightness.light;
  final scheme = ColorScheme.fromSeed(
    seedColor: seedColor,
    brightness: brightness,
  ).copyWith(
    // The seed's generated primary drifts away from the brand teal; buttons should be the teal.
    primary: light ? seedColor : const Color(0xFF7FC4BE),
    onPrimary: light ? Colors.white : const Color(0xFF0F1716),
    surface: light ? Colors.white : const Color(0xFF172120),
    outlineVariant: light ? const Color(0xFFE3E7E6) : const Color(0xFF26302F),
  );

  final background = light ? const Color(0xFFFCFBF8) : const Color(0xFF0F1716);
  final fieldFill = light ? const Color(0xFFF7F8F7) : const Color(0xFF1C2726);
  final fieldBorder = OutlineInputBorder(
    borderRadius: BorderRadius.circular(Shape.cellRadius),
    borderSide: BorderSide(color: scheme.outlineVariant),
  );

  return ThemeData(
    colorScheme: scheme,
    fontFamily: fontFamily,
    scaffoldBackgroundColor: background,

    // One surface from the status bar down. Material's default tints the bar a step away from the
    // page and then tints it again once anything scrolls under it, so every screen opened with a
    // seam across the top and the seam changed colour as you scrolled. A hairline says "this is
    // the header" without the page being two colours.
    appBarTheme: AppBarTheme(
      backgroundColor: background,
      surfaceTintColor: Colors.transparent,
      scrolledUnderElevation: 0,
      centerTitle: false,
      shape: Border(bottom: BorderSide(color: scheme.outlineVariant)),
    ),

    // Outlined, not raised. A card carried both a shadow and a hairline, which is two ways of
    // saying the same thing, and the shadow is the one that stops a list of eight from being
    // restful. It also flattens the tone outlines: an amber card has to be the thing that stands
    // out, and it cannot while every card beside it is lifted off the page.
    cardTheme: CardThemeData(
      elevation: 0,
      color: scheme.surface,
      surfaceTintColor: Colors.transparent,
      margin: EdgeInsets.zero,
      shape: cardShape,
    ),

    // Same reason as the app bar: the bar sat a step away from the page it belongs to, which put a
    // second seam across the bottom of every manager screen.
    navigationBarTheme: NavigationBarThemeData(
      backgroundColor: background,
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      indicatorColor: shiftFill,
    ),

    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: fieldFill,
      border: fieldBorder,
      enabledBorder: fieldBorder,
      focusedBorder: fieldBorder.copyWith(
        borderSide: BorderSide(color: scheme.primary, width: 1.5),
      ),
      errorBorder: fieldBorder.copyWith(borderSide: const BorderSide(color: unavailableInk)),
      focusedErrorBorder: fieldBorder.copyWith(
        borderSide: const BorderSide(color: unavailableInk, width: 1.5),
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        minimumSize: const Size(64, 48),
        shape: const StadiumBorder(),
        side: BorderSide(color: scheme.outline),
        textStyle: const TextStyle(fontFamily: fontFamily, fontWeight: FontWeight.w600),
      ),
    ),
    chipTheme: ChipThemeData(
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Shape.pillRadius)),
      side: BorderSide(color: scheme.outlineVariant),
      backgroundColor: scheme.surface,
      selectedColor: shiftFill,
      checkmarkColor: shiftInk,
    ),
    bottomSheetTheme: BottomSheetThemeData(
      backgroundColor: scheme.surface,
      surfaceTintColor: Colors.transparent,
      showDragHandle: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(Shape.sheetRadius)),
      ),
    ),
    dialogTheme: DialogThemeData(
      backgroundColor: scheme.surface,
      surfaceTintColor: Colors.transparent,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Shape.sheetRadius)),
    ),
    snackBarTheme: SnackBarThemeData(
      behavior: SnackBarBehavior.floating,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Shape.cellRadius)),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size.fromHeight(52),
        shape: const StadiumBorder(),
        textStyle: const TextStyle(fontFamily: fontFamily, fontSize: 16, fontWeight: FontWeight.w700),
      ),
    ),

    // The generated container for this seed is a far brighter cyan than anything else on screen --
    // the same colour this file already refuses for the state fills. A floating button and a
    // filled button are the same promise, so they are the same colour.
    floatingActionButtonTheme: FloatingActionButtonThemeData(
      backgroundColor: scheme.primary,
      foregroundColor: scheme.onPrimary,
      elevation: 2,
      shape: const StadiumBorder(),
    ),
  );
}
