/// What the self-service endpoints actually return, narrowed to the fields the home screen reads.
///
/// Each model takes the payload shape verified against a running API rather than a guessed one;
/// where a list endpoint pages ({items: [...]}) and another answers a bare array, [essRows] absorbs
/// the difference so no caller has to care.
library;

import '../../l10n/app_localizations.dart';

/// A credential's category is an enum name on the wire ("ProfessionalLicense"), which is a thing to
/// translate, not a thing to print. Shared rather than repeated because two screens now name the
/// same licence and the employee should not be told it is "الترخيص المهني" on one and
/// "ProfessionalLicense" on the other.
String credentialCategoryName(String category, AppLocalizations l10n) => switch (category) {
      'ProfessionalLicense' => l10n.credentialProfessionalLicense,
      _ => l10n.credentialGeneric,
    };

/// Arabic locale data renders digits as Arabic-Indic (٠١٢). Every number these screens write
/// themselves -- a balance, a count of days -- comes out Western, and the designs are Western
/// throughout, so leaving intl's output alone puts both scripts in one card.
String westernDigits(String value) {
  const arabicIndicZero = 0x0660;
  return String.fromCharCodes(value.runes.map((rune) =>
      rune >= arabicIndicZero && rune <= arabicIndicZero + 9 ? rune - arabicIndicZero + 0x30 : rune));
}

/// Wraps a run in a left-to-right isolate so the bidi algorithm cannot reorder it inside Arabic
/// text. Without it a range of times renders end-first on an RTL line, turning a day shift into
/// what reads as a night one. Written as escapes because the characters themselves are invisible.
/// Built from code points rather than written out: these characters are invisible in a source
/// file, and an invisible character in a string literal is a thing nobody can review.
final _lri = String.fromCharCode(0x2066); // LEFT-TO-RIGHT ISOLATE
final _pdi = String.fromCharCode(0x2069); // POP DIRECTIONAL ISOLATE

String ltrIsolate(String value) => '$_lri$value$_pdi';

/// HH:mm from a time-of-day offset, without going through a locale that would switch scripts.
String formatTimeOfDay(Duration time) {
  final hours = time.inHours % 24;
  final minutes = time.inMinutes % 60;
  return '${hours.toString().padLeft(2, '0')}:${minutes.toString().padLeft(2, '0')}';
}

List<Map<String, dynamic>> essRows(dynamic payload) {
  final list = payload is List ? payload : (payload is Map ? payload['items'] : null);
  if (list is! List) return const [];
  return list.whereType<Map>().map((row) => row.cast<String, dynamic>()).toList();
}

/// "07:00:00" -> 7h 0m. Returns null rather than throwing: a malformed time should cost the card
/// its times, not the whole screen.
Duration? parseApiTime(String? raw) {
  if (raw == null) return null;
  final parts = raw.split(':');
  if (parts.length < 2) return null;
  final hours = int.tryParse(parts[0]);
  final minutes = int.tryParse(parts[1]);
  if (hours == null || minutes == null) return null;
  return Duration(hours: hours, minutes: minutes);
}

DateTime? _parseDate(String? raw) => raw == null ? null : DateTime.tryParse(raw);

class EssProfile {
  const EssProfile({required this.fullName, required this.arabicFullName, required this.employeeNumber});

  final String fullName;
  final String? arabicFullName;
  final String employeeNumber;

  /// The Arabic name is the one on file for an Arabic reader; falling back rather than showing a
  /// transliteration nobody wrote.
  String displayName(String languageCode) =>
      languageCode == 'ar' && (arabicFullName?.isNotEmpty ?? false) ? arabicFullName! : fullName;

  factory EssProfile.fromJson(Map<String, dynamic> json) => EssProfile(
        fullName: (json['fullName'] as String?) ?? '',
        arabicFullName: json['arabicFullName'] as String?,
        employeeNumber: (json['employeeNumber'] as String?) ?? '',
      );
}

class RosterPeriod {
  const RosterPeriod({required this.id, required this.orgUnitName, required this.status});

  final String id;
  final String orgUnitName;
  final String status;

  bool get isPublished => status == 'Published' || status == 'Modified';

  factory RosterPeriod.fromJson(Map<String, dynamic> json) => RosterPeriod(
        id: json['id'] as String,
        orgUnitName: (json['orgUnitName'] as String?) ?? '',
        status: (json['status'] as String?) ?? '',
      );
}

class RosterEntry {
  const RosterEntry({
    required this.id,
    required this.date,
    required this.shiftName,
    required this.start,
    required this.end,
    required this.crossesMidnight,
  });

  /// Needed to claim an open one; the home screen only ever reads the shift it describes.
  final String id;

  final DateTime date;
  final String shiftName;
  final Duration? start;
  final Duration? end;
  final bool crossesMidnight;

  /// A shift that runs past midnight ends on the following day, so its length is the wrap-around
  /// difference rather than end - start.
  Duration? get length {
    if (start == null || end == null) return null;
    final span = end! - start!;
    return span.isNegative || crossesMidnight ? span + const Duration(hours: 24) : span;
  }

  static RosterEntry? fromJson(Map<String, dynamic> json) {
    final date = _parseDate(json['entryDate'] as String?);
    if (date == null) return null;
    return RosterEntry(
      id: '${json['id'] ?? ''}',
      date: date,
      shiftName: (json['shiftName'] as String?) ?? '',
      start: parseApiTime(json['shiftStartTime'] as String?),
      end: parseApiTime(json['shiftEndTime'] as String?),
      crossesMidnight: json['shiftCrossesMidnight'] == true,
    );
  }
}

class LeaveBalance {
  const LeaveBalance({
    required this.leaveTypeId,
    required this.leaveTypeName,
    required this.leaveTypeArabicName,
    required this.remainingDays,
  });

  /// Carried so a balance can be matched to a leave type by identity rather than by name. Two
  /// types can be renamed into each other; their ids cannot.
  final String leaveTypeId;

  final String leaveTypeName;

  /// Null for a type nobody has given an Arabic name to, which [displayName] falls back from.
  final String? leaveTypeArabicName;

  final double remainingDays;

  /// The same choice [LeaveType.displayName] makes, from the row itself rather than from the
  /// catalog beside it: the home screen reads one balance and has no reason to fetch a whole
  /// catalog to find out what to call it.
  String displayName(String language) =>
      language.startsWith('ar') && (leaveTypeArabicName?.isNotEmpty ?? false)
          ? leaveTypeArabicName!
          : leaveTypeName;

  factory LeaveBalance.fromJson(Map<String, dynamic> json) => LeaveBalance(
        leaveTypeId: '${json['leaveTypeId'] ?? ''}',
        leaveTypeName: (json['leaveTypeName'] as String?) ?? '',
        leaveTypeArabicName: json['leaveTypeArabicName'] as String?,
        remainingDays: (json['remainingBalance'] as num?)?.toDouble() ?? 0,
      );
}

class EmployeeCredential {
  const EmployeeCredential({
    required this.category,
    required this.credentialNumber,
    required this.expiry,
    required this.status,
  });

  final String category;
  final String credentialNumber;
  final DateTime? expiry;
  final String status;

  /// Whole days from today, floor'd -- an expiry later today is 0 days left, not 1.
  int? daysUntilExpiry(DateTime now) {
    if (expiry == null) return null;
    final today = DateTime(now.year, now.month, now.day);
    return DateTime(expiry!.year, expiry!.month, expiry!.day).difference(today).inDays;
  }

  static EmployeeCredential? fromJson(Map<String, dynamic> json) {
    final number = json['credentialNumber'] as String?;
    if (number == null) return null;
    return EmployeeCredential(
      category: (json['category'] as String?) ?? '',
      credentialNumber: number,
      expiry: _parseDate(json['expiryDate'] as String?),
      status: (json['status'] as String?) ?? '',
    );
  }
}
