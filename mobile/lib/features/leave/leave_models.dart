/// Asking for leave, and seeing what came of it.
///
/// The home screen has shown a leave balance since the first build and there has never been a way
/// to use it: the endpoints have been there all along, and the number on the card was the end of
/// the road. This is the other half.
library;

/// A row from the leave-type catalog. Reference data, so the form stores the id and never the name
/// -- and shows the Arabic name when there is one, which is why both are kept.
class LeaveType {
  const LeaveType({
    required this.id,
    required this.name,
    required this.arabicName,
    required this.isPaid,
  });

  final String id;
  final String name;
  final String? arabicName;
  final bool isPaid;

  String displayName(String language) =>
      language.startsWith('ar') && (arabicName?.isNotEmpty ?? false) ? arabicName! : name;

  /// Inactive types are dropped rather than shown greyed: a catalog entry somebody deactivated is
  /// not a choice, and listing it only invites a request the server will refuse.
  static LeaveType? fromJson(Map<String, dynamic> json) {
    if (json['isActive'] == false) return null;

    return LeaveType(
      id: '${json['id']}',
      name: '${json['name'] ?? ''}',
      arabicName: json['arabicName'] as String?,
      isPaid: json['isPaid'] == true,
    );
  }
}

/// One of the employee's own requests, in whatever state it reached.
class MyLeaveRequest {
  const MyLeaveRequest({
    required this.id,
    required this.leaveTypeId,
    required this.leaveTypeName,
    required this.startDate,
    required this.endDate,
    required this.totalDays,
    required this.isHalfDay,
    required this.reason,
    required this.status,
    required this.rejectionReason,
    required this.createdAt,
  });

  final String id;

  /// Kept so the row can be named from the catalog, which has the Arabic name the request payload
  /// does not carry.
  final String leaveTypeId;

  final String leaveTypeName;
  final DateTime startDate;
  final DateTime endDate;

  /// Working days, counted by the server against the facility's calendar. The phone cannot work
  /// this out -- it does not know the facility's holidays -- which is why it is shown after the
  /// fact rather than predicted on the form.
  final double totalDays;

  final bool isHalfDay;
  final String? reason;
  final String status;
  final String? rejectionReason;
  final DateTime? createdAt;

  bool get isPending => status == 'Pending' || status == 'Draft';
  bool get isApproved => status == 'Approved';
  bool get isRejected => status == 'Rejected';

  /// Mirrors CancelLeaveRequestCommandHandler: anything not yet decided, and an approved request
  /// whose first day has not arrived. Reproduced here so a button that cannot work is not offered,
  /// and the server stays the one that decides -- it refuses either way.
  bool canCancel(DateTime today) =>
      isPending || (isApproved && DateTime(today.year, today.month, today.day).isBefore(startDate));

  static MyLeaveRequest? fromJson(Map<String, dynamic> json) {
    final start = DateTime.tryParse('${json['startDate']}');
    final end = DateTime.tryParse('${json['endDate']}');
    if (start == null || end == null) return null;

    return MyLeaveRequest(
      id: '${json['id']}',
      leaveTypeId: '${json['leaveTypeId'] ?? ''}',
      leaveTypeName: '${json['leaveTypeName'] ?? ''}',
      startDate: DateTime(start.year, start.month, start.day),
      endDate: DateTime(end.year, end.month, end.day),
      totalDays: (json['totalDays'] as num?)?.toDouble() ?? 0,
      isHalfDay: json['isHalfDay'] == true,
      reason: json['reason'] as String?,
      status: '${json['status'] ?? ''}',
      rejectionReason: json['rejectionReason'] as String?,
      createdAt: DateTime.tryParse('${json['createdAt']}'),
    );
  }
}

/// What the form holds until it is sent. Complete means the server has everything it needs; every
/// other refusal is a policy question the phone cannot answer for itself.
class LeaveDraft {
  const LeaveDraft({
    this.leaveTypeId,
    this.startDate,
    this.endDate,
    this.isHalfDay = false,
    this.reason,
  });

  final String? leaveTypeId;
  final DateTime? startDate;
  final DateTime? endDate;
  final bool isHalfDay;
  final String? reason;

  bool get isComplete => leaveTypeId != null && startDate != null && endDate != null;

  /// Half a day is half of *one* day. The API rejects the combination outright, so the form keeps
  /// the two in step rather than letting someone build a request that cannot be sent.
  LeaveDraft withDates(DateTime start, DateTime end) => LeaveDraft(
    leaveTypeId: leaveTypeId,
    startDate: start,
    endDate: end,
    isHalfDay: isHalfDay && start == end,
    reason: reason,
  );

  LeaveDraft withHalfDay(bool value) => LeaveDraft(
    leaveTypeId: leaveTypeId,
    startDate: startDate,
    endDate: value ? startDate : endDate,
    isHalfDay: value,
    reason: reason,
  );

  LeaveDraft withType(String? id) => LeaveDraft(
    leaveTypeId: id,
    startDate: startDate,
    endDate: endDate,
    isHalfDay: isHalfDay,
    reason: reason,
  );

  LeaveDraft withReason(String? value) => LeaveDraft(
    leaveTypeId: leaveTypeId,
    startDate: startDate,
    endDate: endDate,
    isHalfDay: isHalfDay,
    reason: value,
  );

  Map<String, dynamic> toJson() => {
    'leaveTypeId': leaveTypeId,
    'startDate': apiDate(startDate!),
    'endDate': apiDate(endDate!),
    'isHalfDay': isHalfDay,
    'reason': (reason?.trim().isEmpty ?? true) ? null : reason!.trim(),
    'attachmentDocumentId': null,
  };
}

String apiDate(DateTime date) =>
    '${date.year.toString().padLeft(4, '0')}-'
    '${date.month.toString().padLeft(2, '0')}-'
    '${date.day.toString().padLeft(2, '0')}';
