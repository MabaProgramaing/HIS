import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/attendance/attendance_controller.dart';

void main() {
  Map<String, dynamic> json({
    int worked = 660,
    int required = 660,
    int late = 0,
    int early = 0,
    int overtime = 0,
    bool missingPunch = false,
    bool absent = false,
    bool onLeave = false,
  }) =>
      {
        'employeeName': 'Sara H',
        'attendanceDate': '2026-09-27',
        'shiftName': 'Day 12h',
        'checkInAt': '2026-09-27T07:20:00+00:00',
        'checkOutAt': '2026-09-27T19:00:00+00:00',
        'workingMinutes': worked,
        'requiredMinutes': required,
        'lateMinutes': late,
        'earlyLeaveMinutes': early,
        'overtimeMinutes': overtime,
        'hasMissingPunch': missingPunch,
        'isAbsent': absent,
        'isOnApprovedLeave': onLeave,
      };

  group('parsing', () {
    test('reads the shape the team attendance endpoint returns', () {
      final day = AttendanceDay.fromJson(json(late: 10, overtime: 11))!;

      expect(day.employeeName, 'Sara H');
      expect(day.shiftName, 'Day 12h');
      expect(day.date, DateTime(2026, 9, 27));
      expect(day.lateMinutes, 10);
      expect(day.overtimeMinutes, 11);
    });

    test('survives a day with no punches at all', () {
      final day = AttendanceDay.fromJson({
        'employeeName': 'Sara H',
        'attendanceDate': '2026-09-27',
        'isAbsent': true,
      })!;

      expect(day.checkIn, isNull);
      expect(day.checkOut, isNull);
      expect(day.workedMinutes, 0);
      expect(day.isAbsent, isTrue);
    });

    test('is dropped rather than guessed at when it carries no date', () {
      expect(AttendanceDay.fromJson({'employeeName': 'Sara H'}), isNull);
    });
  });

  group('needsAttention', () {
    test('a clean full day does not', () {
      expect(AttendanceDay.fromJson(json())!.needsAttention, isFalse);
    });

    test('lateness, leaving early, a missing punch and an absence all do', () {
      expect(AttendanceDay.fromJson(json(late: 10))!.needsAttention, isTrue);
      expect(AttendanceDay.fromJson(json(early: 15))!.needsAttention, isTrue);
      expect(AttendanceDay.fromJson(json(missingPunch: true))!.needsAttention, isTrue);
      expect(AttendanceDay.fromJson(json(absent: true))!.needsAttention, isTrue);
    });

    test('working over does not, or an honest long shift would flag every day', () {
      expect(AttendanceDay.fromJson(json(worked: 720, overtime: 60))!.needsAttention, isFalse);
    });

    test('an arrival inside the shift grace is not late, so it does not flag', () {
      // The API reports lateMinutes 0 for an arrival within grace; nothing here second-guesses it.
      expect(AttendanceDay.fromJson(json(late: 0, worked: 656))!.needsAttention, isFalse);
    });
  });
}
