import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'package:intl/intl.dart';

import '../../core/network/api_client.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';

/// One person's day, as the recalculation worked it out from their punches.
///
/// The minute counts are what the screen is for: a manager scanning a week wants to see who was
/// short, who was over, and who has a day the system could not close at all.
class AttendanceDay {
  const AttendanceDay({
    required this.employeeName,
    required this.date,
    required this.shiftName,
    required this.checkIn,
    required this.checkOut,
    required this.workedMinutes,
    required this.requiredMinutes,
    required this.lateMinutes,
    required this.earlyLeaveMinutes,
    required this.overtimeMinutes,
    required this.hasMissingPunch,
    required this.isAbsent,
    required this.isOnApprovedLeave,
  });

  final String employeeName;
  final DateTime date;
  final String? shiftName;
  final DateTime? checkIn;
  final DateTime? checkOut;
  final int workedMinutes;
  final int requiredMinutes;
  final int lateMinutes;
  final int earlyLeaveMinutes;
  final int overtimeMinutes;
  final bool hasMissingPunch;
  final bool isAbsent;
  final bool isOnApprovedLeave;

  /// Whether this day carries something a manager would act on, which is what the card's outline
  /// marks. Deliberately narrower than the server's `exceptionsOnly` filter, which also counts
  /// overtime: working over is a fact worth showing, not something that needs a decision, and a
  /// week of honest long shifts would otherwise outline every card. The two are not the same
  /// question, so the filter is labelled as the system's definition rather than as this one.
  bool get needsAttention => hasMissingPunch || isAbsent || lateMinutes > 0 || earlyLeaveMinutes > 0;

  static AttendanceDay? fromJson(Map<String, dynamic> json) {
    final date = DateTime.tryParse('${json['attendanceDate']}');
    if (date == null) return null;

    int minutes(String key) => (json[key] as num?)?.round() ?? 0;

    return AttendanceDay(
      employeeName: '${json['employeeName'] ?? ''}',
      date: date,
      shiftName: json['shiftName'] as String?,
      checkIn: DateTime.tryParse('${json['checkInAt']}'),
      checkOut: DateTime.tryParse('${json['checkOutAt']}'),
      workedMinutes: minutes('workingMinutes'),
      requiredMinutes: minutes('requiredMinutes'),
      lateMinutes: minutes('lateMinutes'),
      earlyLeaveMinutes: minutes('earlyLeaveMinutes'),
      overtimeMinutes: minutes('overtimeMinutes'),
      hasMissingPunch: json['hasMissingPunch'] == true,
      isAbsent: json['isAbsent'] == true,
      isOnApprovedLeave: json['isOnApprovedLeave'] == true,
    );
  }
}

/// A correction this employee has asked for on one of their own days.
///
/// Carried alongside the days so a day already queried is not offered up for a second request --
/// the manager has one of these to decide already, and a duplicate says nothing new.
class AttendanceCorrection {
  const AttendanceCorrection({required this.date, required this.status});

  final DateTime date;
  final String status;

  bool get isPending => status == 'Pending';

  static AttendanceCorrection? fromJson(Map<String, dynamic> json) {
    final date = DateTime.tryParse('${json['attendanceDate']}');
    if (date == null) return null;

    return AttendanceCorrection(
      date: DateTime(date.year, date.month, date.day),
      status: '${json['status'] ?? ''}',
    );
  }
}

/// Which kind of correction is being asked for. The three the API accepts, and they are three
/// different stories: a punch that never registered, a time that registered wrongly, and a day
/// with nothing on it at all.
enum CorrectionKind {
  missingPunch('MissingPunchCorrection'),
  timeCorrection('TimeCorrection'),
  wholeDay('ManualAddition');

  const CorrectionKind(this.wireName);

  final String wireName;

  /// What the day itself suggests, so the common case is already chosen. A day the system could
  /// not close is almost always a missing punch; a day with nothing on it is a day to add.
  static CorrectionKind forDay(AttendanceDay day) {
    if (day.hasMissingPunch) return CorrectionKind.missingPunch;
    if (day.checkIn == null && day.checkOut == null) return CorrectionKind.wholeDay;
    return CorrectionKind.timeCorrection;
  }
}

final attendanceRepositoryProvider = Provider<AttendanceRepository>(
  (ref) => AttendanceRepository(ref.watch(apiClientProvider)),
);

class AttendanceRepository {
  AttendanceRepository(this._dio);

  final Dio _dio;

  Future<List<AttendanceDay>> team({
    required DateTime from,
    required DateTime to,
    required bool exceptionsOnly,
  }) async {
    final response = await _dio.get<dynamic>('/hr/mss/team/attendance', queryParameters: {
      'dateFrom': _apiDate(from),
      'dateTo': _apiDate(to),
      'exceptionsOnly': exceptionsOnly,
    });

    final days = essRows(response.data).map(AttendanceDay.fromJson).nonNulls.toList()
      ..sort((a, b) {
        final byDate = b.date.compareTo(a.date); // most recent first
        return byDate != 0 ? byDate : a.employeeName.compareTo(b.employeeName);
      });
    return days;
  }

  /// The caller's own days. The same shape the team endpoint returns, because it is the same
  /// record read through a different door.
  Future<List<AttendanceDay>> mine({required DateTime from, required DateTime to}) async {
    final response = await _dio.get<dynamic>('/hr/ess/attendance', queryParameters: {
      'dateFrom': _apiDate(from),
      'dateTo': _apiDate(to),
    });

    final days = essRows(response.data).map(AttendanceDay.fromJson).nonNulls.toList()
      ..sort((a, b) => b.date.compareTo(a.date));
    return days;
  }

  Future<List<AttendanceCorrection>> myCorrections() async {
    final response = await _dio.get<dynamic>('/hr/ess/attendance/corrections');
    return essRows(response.data).map(AttendanceCorrection.fromJson).nonNulls.toList();
  }

  /// Times go up as instants. The picker works in the phone's own zone, which is the zone the
  /// screen showed the recorded punches in, so what is sent back is the time the employee read.
  Future<void> submitCorrection({
    required DateTime date,
    required CorrectionKind kind,
    required DateTime? checkIn,
    required DateTime? checkOut,
    required String reason,
  }) =>
      _dio.post<dynamic>('/hr/ess/attendance/corrections', data: {
        'attendanceDate': _apiDate(date),
        'adjustmentType': kind.wireName,
        'requestedCheckInAt': checkIn?.toUtc().toIso8601String(),
        'requestedCheckOutAt': checkOut?.toUtc().toIso8601String(),
        'reason': reason,
      });
}

String _apiDate(DateTime date) =>
    '${date.year.toString().padLeft(4, '0')}-'
    '${date.month.toString().padLeft(2, '0')}-'
    '${date.day.toString().padLeft(2, '0')}';

/// The window the screen asks for. A week back from today is what a manager checking on their team
/// is looking at; anything longer is a report, and a report is not a thing to read on a phone.
const attendanceWindowDays = 7;

typedef AttendanceQuery = ({bool exceptionsOnly});

/// The employee's own week, with whatever they have already asked to have corrected.
class MyAttendance {
  const MyAttendance({required this.days, required this.corrections});

  final List<AttendanceDay> days;
  final List<AttendanceCorrection> corrections;

  bool hasPendingCorrection(AttendanceDay day) =>
      corrections.any((c) => c.isPending && c.date == DateTime(day.date.year, day.date.month, day.date.day));
}

final myAttendanceProvider = FutureProvider.autoDispose<MyAttendance>((ref) async {
  final repository = ref.watch(attendanceRepositoryProvider);
  final now = DateTime.now();
  final today = DateTime(now.year, now.month, now.day);

  final (days, corrections) = await (
    repository.mine(from: today.subtract(const Duration(days: attendanceWindowDays - 1)), to: today),
    repository.myCorrections(),
  ).wait;

  return MyAttendance(days: days, corrections: corrections);
});

final teamAttendanceProvider =
    FutureProvider.autoDispose.family<List<AttendanceDay>, AttendanceQuery>((ref, query) {
  final now = DateTime.now();
  final today = DateTime(now.year, now.month, now.day);

  return ref.watch(attendanceRepositoryProvider).team(
        from: today.subtract(const Duration(days: attendanceWindowDays - 1)),
        to: today,
        exceptionsOnly: query.exceptionsOnly,
      );
});

/// The recorded punches, isolated because a pair of times is all digits and neutrals and an RTL
/// line reads them back to front -- an arrival at seven as a departure at seven.
String punchRange(AttendanceDay day, String language, AppLocalizations l10n) {
  final format = DateFormat.Hm(language);
  final inAt = day.checkIn, outAt = day.checkOut;

  if (inAt == null && outAt == null) return l10n.attendanceNoPunches;

  return ltrIsolate(
    '${inAt == null ? '—' : westernDigits(format.format(inAt.toLocal()))}'
    ' — '
    '${outAt == null ? '—' : westernDigits(format.format(outAt.toLocal()))}',
  );
}
