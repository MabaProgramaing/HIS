import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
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
}

String _apiDate(DateTime date) =>
    '${date.year.toString().padLeft(4, '0')}-'
    '${date.month.toString().padLeft(2, '0')}-'
    '${date.day.toString().padLeft(2, '0')}';

/// The window the screen asks for. A week back from today is what a manager checking on their team
/// is looking at; anything longer is a report, and a report is not a thing to read on a phone.
const attendanceWindowDays = 7;

typedef AttendanceQuery = ({bool exceptionsOnly});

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
