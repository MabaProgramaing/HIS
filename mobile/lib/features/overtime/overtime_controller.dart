import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';

/// Why the extra hours were worked. Reference data on the wire, so the form stores the name the
/// API knows and the screen says it in the reader's language.
///
/// All six are offered. Which of them an employee may claim is a policy question, and a phone that
/// hid three of them would be answering it quietly on the policy's behalf.
enum OvertimeKind {
  planned('Planned'),
  unplanned('Unplanned'),
  emergency('Emergency'),
  roster('Roster'),
  holiday('Holiday'),
  night('Night');

  const OvertimeKind(this.wireName);

  final String wireName;

  static OvertimeKind? parse(String? value) {
    for (final kind in OvertimeKind.values) {
      if (kind.wireName == value) return kind;
    }
    return null;
  }
}

/// One of the employee's own overtime requests, in whatever state it reached.
class MyOvertimeRequest {
  const MyOvertimeRequest({
    required this.id,
    required this.kind,
    required this.date,
    required this.hours,
    required this.reason,
    required this.status,
    required this.approvalComments,
    required this.validatedMinutes,
  });

  final String id;

  /// Null when the payload names a type this build does not know, which is shown as nothing rather
  /// than guessed -- the date and the hours are the row, and the label is the decoration.
  final OvertimeKind? kind;

  final DateTime date;
  final double hours;
  final String? reason;
  final String status;
  final String? approvalComments;

  /// What the hours turned out to be once somebody checked them against the day. Set only after
  /// validation, and worth showing precisely because it can differ from what was asked for.
  final int? validatedMinutes;

  bool get isPending => status == 'Pending';
  bool get isApproved => status == 'Approved';
  bool get isRejected => status == 'Rejected';
  bool get isValidated => status == 'Validated';

  static MyOvertimeRequest? fromJson(Map<String, dynamic> json) {
    final date = DateTime.tryParse('${json['overtimeDate']}');
    if (date == null) return null;

    return MyOvertimeRequest(
      id: '${json['id']}',
      kind: OvertimeKind.parse(json['type'] as String?),
      date: DateTime(date.year, date.month, date.day),
      hours: (json['requestedHours'] as num?)?.toDouble() ?? 0,
      reason: json['reason'] as String?,
      status: '${json['status'] ?? ''}',
      approvalComments: json['approvalComments'] as String?,
      validatedMinutes: (json['validatedActualMinutes'] as num?)?.round(),
    );
  }
}

/// What the form holds until it is sent.
class OvertimeDraft {
  const OvertimeDraft({this.kind, this.date, this.hours, this.reason});

  final OvertimeKind? kind;
  final DateTime? date;

  /// Null while the field is empty or holds something that is not a number. Kept nullable rather
  /// than defaulted to zero so "nothing typed yet" and "zero hours" stay different things -- the
  /// API refuses the second.
  final double? hours;

  final String? reason;

  bool get isComplete => kind != null && date != null && (hours ?? 0) > 0;

  OvertimeDraft withKind(OvertimeKind? value) =>
      OvertimeDraft(kind: value, date: date, hours: hours, reason: reason);

  OvertimeDraft withDate(DateTime value) =>
      OvertimeDraft(kind: kind, date: value, hours: hours, reason: reason);

  /// Accepts a comma as the decimal mark, because an Arabic keyboard offers one and "2,5" is what
  /// somebody typing half an hour past two will produce.
  OvertimeDraft withHours(String text) => OvertimeDraft(
        kind: kind,
        date: date,
        hours: double.tryParse(text.trim().replaceAll(',', '.')),
        reason: reason,
      );

  OvertimeDraft withReason(String? value) =>
      OvertimeDraft(kind: kind, date: date, hours: hours, reason: value);

  Map<String, dynamic> toJson() => {
        'type': kind!.wireName,
        'overtimeDate': apiDate(date!),
        'requestedHours': hours,
        'reason': (reason?.trim().isEmpty ?? true) ? null : reason!.trim(),
      };
}

String apiDate(DateTime date) =>
    '${date.year.toString().padLeft(4, '0')}-'
    '${date.month.toString().padLeft(2, '0')}-'
    '${date.day.toString().padLeft(2, '0')}';

final overtimeRepositoryProvider = Provider<OvertimeRepository>(
  (ref) => OvertimeRepository(ref.watch(apiClientProvider)),
);

class OvertimeRepository {
  OvertimeRepository(this._dio);

  final Dio _dio;

  Future<List<MyOvertimeRequest>> mine() async {
    final response = await _dio.get<dynamic>('/hr/ess/overtime-requests');
    final rows = essRows(response.data).map(MyOvertimeRequest.fromJson).nonNulls.toList()
      ..sort((a, b) => b.date.compareTo(a.date));
    return rows;
  }

  Future<void> submit(OvertimeDraft draft) =>
      _dio.post<dynamic>('/hr/ess/overtime-requests', data: draft.toJson());
}

final myOvertimeProvider =
    FutureProvider.autoDispose<List<MyOvertimeRequest>>((ref) => ref.watch(overtimeRepositoryProvider).mine());

/// The one refusal an employee can do something about: they have already asked about this day.
String? overtimeRefusal(DioException error, AppLocalizations l10n) {
  final payload = error.response?.data;
  if (payload is! Map) return null;

  return switch ('${payload['title'] ?? ''}') {
    'OvertimeRequest.DuplicateForDate' => l10n.overtimeDuplicate,
    _ => payload['detail'] as String?,
  };
}
