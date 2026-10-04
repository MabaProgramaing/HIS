import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/attendance/attendance_controller.dart';
import 'package:greenland_hr/features/attendance/my_attendance_page.dart';

void main() {
  AttendanceDay day({
    String date = '2026-09-28',
    String? checkIn = '2026-09-28T07:20:00+00:00',
    String? checkOut = '2026-09-28T19:00:00+00:00',
    bool missingPunch = false,
    bool absent = false,
  }) =>
      AttendanceDay.fromJson({
        'employeeName': 'Sara H',
        'attendanceDate': date,
        'shiftName': 'Day 12h',
        'checkInAt': checkIn,
        'checkOutAt': checkOut,
        'workingMinutes': 660,
        'requiredMinutes': 660,
        'lateMinutes': 0,
        'earlyLeaveMinutes': 0,
        'overtimeMinutes': 0,
        'hasMissingPunch': missingPunch,
        'isAbsent': absent,
        'isOnApprovedLeave': false,
      })!;

  group('what a day suggests correcting', () {
    test('a day the system could not close is a missing punch', () {
      expect(CorrectionKind.forDay(day(missingPunch: true)), CorrectionKind.missingPunch);
    });

    test('a day with nothing on it at all is a day to add', () {
      expect(
        CorrectionKind.forDay(day(checkIn: null, checkOut: null)),
        CorrectionKind.wholeDay,
      );
    });

    test('a day that looks complete is a time to fix, not a day to invent', () {
      expect(CorrectionKind.forDay(day()), CorrectionKind.timeCorrection);
    });

    test('a missing punch wins over a day that also looks empty', () {
      // Both are true of a half-recorded day; the system's own flag is the better story.
      expect(
        CorrectionKind.forDay(day(checkOut: null, missingPunch: true)),
        CorrectionKind.missingPunch,
      );
    });

    test('each kind carries the name the API expects', () {
      expect(CorrectionKind.missingPunch.wireName, 'MissingPunchCorrection');
      expect(CorrectionKind.timeCorrection.wireName, 'TimeCorrection');
      expect(CorrectionKind.wholeDay.wireName, 'ManualAddition');
    });
  });

  group('a day already queried', () {
    AttendanceCorrection correction(String date, String status) =>
        AttendanceCorrection.fromJson({'attendanceDate': date, 'status': status})!;

    test('is matched to its day, whatever time the timestamp carries', () {
      final data = MyAttendance(
        days: [day()],
        corrections: [correction('2026-09-28T00:00:00+00:00', 'Pending')],
      );

      expect(data.hasPendingCorrection(day()), isTrue);
    });

    test('a settled one no longer holds the day, so it can be queried again', () {
      // A rejected correction is not a reason to stop someone asking about the same day.
      for (final settled in ['Applied', 'Rejected']) {
        final data = MyAttendance(days: [day()], corrections: [correction('2026-09-28', settled)]);

        expect(data.hasPendingCorrection(day()), isFalse, reason: settled);
      }
    });

    test('one on a different day does not hold this one', () {
      final data = MyAttendance(days: [day()], corrections: [correction('2026-09-27', 'Pending')]);

      expect(data.hasPendingCorrection(day()), isFalse);
    });

    test('an unreadable date is dropped rather than matching everything', () {
      expect(AttendanceCorrection.fromJson({'attendanceDate': null, 'status': 'Pending'}), isNull);
    });
  });

  group('when the shift ended', () {
    final checkIn = DateTime(2026, 9, 27, 19, 0);

    test('a check-out later on the clock is the same night', () {
      final checkOut = DateTime(2026, 9, 27, 23, 30);

      expect(endOfShift(checkIn, checkOut), DateTime(2026, 9, 27, 23, 30));
    });

    test('an earlier one is the next morning, because the shift crossed midnight', () {
      // 19:00 to 07:00 is a night shift. Sent on the day it was picked it would be a shift that
      // ended twelve hours before it started.
      final checkOut = DateTime(2026, 9, 27, 7, 0);

      expect(endOfShift(checkIn, checkOut), DateTime(2026, 9, 28, 7, 0));
    });

    test('the same minute is a full day, not a zero-length shift', () {
      expect(endOfShift(checkIn, DateTime(2026, 9, 27, 19, 0)), DateTime(2026, 9, 28, 19, 0));
    });

    test('one time on its own is left where it was put', () {
      // Which day the other one fell on is exactly what is unknown here.
      expect(endOfShift(null, DateTime(2026, 9, 27, 7, 0)), DateTime(2026, 9, 27, 7, 0));
      expect(endOfShift(checkIn, null), isNull);
    });
  });
}
