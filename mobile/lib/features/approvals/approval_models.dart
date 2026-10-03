/// The four things a manager is asked to decide, flattened into one row shape.
///
/// They are four separate endpoints returning four separate DTOs, and the screen shows them in
/// one list because that is how they arrive at a manager -- as a queue, not as four areas. What
/// each row keeps is only what the decision turns on: who, what, when, why, and how long it has
/// been waiting.
library;


/// Formats a wire date into the short, locale-aware day every queue shows. Passed in rather than
/// built here because the locale belongs to the screen, not to the row.
typedef DayFormatter = String Function(dynamic value);

/// Words a number of hours in the reader's language, for the same reason: "2" under a date says
/// nothing, and "ساعتان" is not something a model can spell.
typedef HoursFormatter = String Function(dynamic value);

enum ApprovalKind { leave, attendance, overtime, shiftSwap }

class PendingApproval {
  const PendingApproval({
    required this.id,
    required this.kind,
    required this.employeeName,
    required this.headline,
    required this.detail,
    required this.reason,
    required this.requestedAt,
    this.counterpartyName,
    this.counterpartyShift,
  });

  final String id;
  final ApprovalKind kind;
  final String employeeName;

  /// What is being asked for, in the employee's terms: a leave type, an overtime type, the kind of
  /// attendance correction.
  final String headline;

  /// The dates or hours the request covers.
  final String detail;

  final String? reason;
  final DateTime? requestedAt;

  /// The colleague on the other side of the request. Only a swap has one, and without it the row
  /// says which shift is moving and not who it is moving to, which is the half of the decision a
  /// manager actually weighs.
  final String? counterpartyName;

  /// What that colleague gives up in exchange, or null when they give up nothing.
  final String? counterpartyShift;

  /// Builds a row from what each queue's own DTO calls things. Kept beside the row rather than in
  /// the repository so the four shapes are readable together: they agree on `id`, `employeeName`
  /// and `createdAt`, and disagree about everything the decision actually turns on.
  static PendingApproval leave(Map<String, dynamic> row, DayFormatter day, String language) =>
      PendingApproval(
        id: '${row['id']}',
        kind: ApprovalKind.leave,
        employeeName: '${row['employeeName'] ?? ''}',
        // A leave type has both names on it. The manager's queue is the same Arabic screen as the
        // employee's own, and was the one place still answering "Annual Leave".
        headline: leaveTypeName(row, language),
        detail: '${day(row['startDate'])} — ${day(row['endDate'])}',
        reason: row['reason'] as String?,
        requestedAt: parseWhen(row['createdAt']),
      );

  static PendingApproval attendance(Map<String, dynamic> row, DayFormatter day) => PendingApproval(
        id: '${row['id']}',
        kind: ApprovalKind.attendance,
        employeeName: '${row['employeeName'] ?? ''}',
        headline: '${row['adjustmentType'] ?? ''}',
        detail: day(row['attendanceDate']),
        reason: row['reason'] as String?,
        requestedAt: parseWhen(row['createdAt']),
      );

  static PendingApproval overtime(Map<String, dynamic> row, DayFormatter day, HoursFormatter hours) =>
      PendingApproval(
        id: '${row['id']}',
        kind: ApprovalKind.overtime,
        employeeName: '${row['employeeName'] ?? ''}',
        // The wire's enum name, worded by the screen -- the same split the swap queue makes.
        headline: '${row['type'] ?? ''}',
        detail: '${day(row['overtimeDate'])} · ${hours(row['requestedHours'])}',
        reason: row['reason'] as String?,
        requestedAt: parseWhen(row['createdAt']),
      );

  /// A swap is the only queue whose subject is two people. The requester is the one the row is
  /// filed under, because they are the one who asked; the other side goes in [counterpartyName].
  static PendingApproval shiftSwap(Map<String, dynamic> row, DayFormatter day) {
    String shift(dynamic date, dynamic name) => '${day(date)} · ${name ?? ''}';

    return PendingApproval(
      id: '${row['id']}',
      kind: ApprovalKind.shiftSwap,
      employeeName: '${row['requesterEmployeeName'] ?? ''}',
      // The wire's enum name, worded by the screen -- the other three kinds carry server text here
      // and this one has to be translated, which is not something a model decides.
      headline: '${row['type'] ?? ''}',
      detail: shift(row['requesterEntryDate'], row['requesterShiftName']),
      counterpartyName: '${row['targetEmployeeName'] ?? ''}',
      // Null for a handover, where nothing comes back and naming a shift would invent one.
      counterpartyShift:
          row['targetEntryDate'] == null ? null : shift(row['targetEntryDate'], row['targetShiftName']),
      reason: row['reason'] as String?,
      requestedAt: parseWhen(row['createdAt']),
    );
  }

  /// Initials for the avatar. Built from whatever the name has rather than assuming two words.
  String get initials {
    final parts = employeeName.trim().split(RegExp(r'\s+')).where((p) => p.isNotEmpty).toList();
    if (parts.isEmpty) return '?';
    if (parts.length == 1) return parts.first.characters;
    return '${parts.first.characters}${parts.last.characters}';
  }
}

extension on String {
  String get characters => isEmpty ? '' : substring(0, 1);
}

/// The leave type as this reader should see it, falling back to the English name for a type nobody
/// has named in Arabic.
String leaveTypeName(Map<String, dynamic> row, String language) {
  final arabic = row['leaveTypeArabicName'] as String?;
  if (language.startsWith('ar') && (arabic?.isNotEmpty ?? false)) return arabic!;
  return '${row['leaveTypeName'] ?? ''}';
}

DateTime? parseWhen(dynamic value) => value == null ? null : DateTime.tryParse('$value');
