/// The three things a manager is asked to decide, flattened into one row shape.
///
/// They are three separate endpoints returning three separate DTOs, and the screen shows them in
/// one list because that is how they arrive at a manager -- as a queue, not as three areas. What
/// each row keeps is only what the decision turns on: who, what, when, why, and how long it has
/// been waiting.
library;

enum ApprovalKind { leave, attendance, overtime }

class PendingApproval {
  const PendingApproval({
    required this.id,
    required this.kind,
    required this.employeeName,
    required this.headline,
    required this.detail,
    required this.reason,
    required this.requestedAt,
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

DateTime? parseWhen(dynamic value) => value == null ? null : DateTime.tryParse('$value');
