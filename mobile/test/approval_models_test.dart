import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/approvals/approval_models.dart';
import 'package:greenland_hr/features/overtime/overtime_page.dart';
import 'package:greenland_hr/l10n/app_localizations_ar.dart';

void main() {
  PendingApproval named(String name) => PendingApproval(
        id: '1',
        kind: ApprovalKind.leave,
        employeeName: name,
        headline: 'Annual Leave',
        detail: 'Oct 12 — Oct 18',
        reason: null,
        requestedAt: null,
      );

  group('initials', () {
    test('takes the first letter of the first and last name', () {
      expect(named('Sara H').initials, 'SH');
      expect(named('Noura K').initials, 'NK');
    });

    test('uses the outer two when there are middle names', () {
      expect(named('Mohammad Ali Yusuf').initials, 'MY');
    });

    test('does not assume two words', () {
      expect(named('Sara').initials, 'S');
    });

    test('survives extra spacing rather than producing a blank avatar', () {
      expect(named('  Sara   H  ').initials, 'SH');
    });

    test('falls back when there is no name at all', () {
      expect(named('').initials, '?');
      expect(named('   ').initials, '?');
    });

    test('works on an Arabic name', () {
      expect(named('نورة كنعان').initials, 'نك');
    });
  });

  group('reading a row from each queue', () {
    String day(dynamic value) => '$value'.split('-').last;
    final ar = AppLocalizationsAr();
    String hours(dynamic value) => hoursLabel((value as num?)?.toDouble() ?? 0, ar);

    test('leave carries the type and the span it covers', () {
      final row = PendingApproval.leave({
        'id': 'a',
        'employeeName': 'Sara H',
        'leaveTypeName': 'Annual Leave',
        'startDate': '2026-10-12',
        'endDate': '2026-10-18',
        'reason': 'Family',
        'createdAt': '2026-10-01T09:00:00+00:00',
      }, day, 'en');

      expect(row.kind, ApprovalKind.leave);
      expect(row.headline, 'Annual Leave');
      expect(row.detail, '12 — 18');
      expect(row.reason, 'Family');
      expect(row.requestedAt, isNotNull);
      expect(row.counterpartyName, isNull);
    });


    test('a leave type is read in the reading language', () {
      Map<String, dynamic> row() => {
            'id': 'a',
            'employeeName': 'Sara H',
            'leaveTypeName': 'Annual Leave',
            'leaveTypeArabicName': 'إجازة سنوية',
            'startDate': '2026-10-12',
            'endDate': '2026-10-18',
            'createdAt': '2026-10-01T09:00:00+00:00',
          };

      expect(PendingApproval.leave(row(), day, 'ar').headline, 'إجازة سنوية');
      expect(PendingApproval.leave(row(), day, 'en').headline, 'Annual Leave');
    });

    test('a type nobody has named in Arabic keeps the name it has', () {
      final row = PendingApproval.leave({
        'id': 'a',
        'employeeName': 'Sara H',
        'leaveTypeName': 'Unpaid Leave',
        'leaveTypeArabicName': null,
        'startDate': '2026-10-12',
        'endDate': '2026-10-18',
        'createdAt': '2026-10-01T09:00:00+00:00',
      }, day, 'ar');

      expect(row.headline, 'Unpaid Leave');
    });

    test('an attendance correction is about one day, so it shows one', () {
      final row = PendingApproval.attendance({
        'id': 'b',
        'employeeName': 'Sara H',
        'adjustmentType': 'MissingCheckOut',
        'attendanceDate': '2026-10-12',
        'createdAt': '2026-10-01T09:00:00+00:00',
      }, day);

      expect(row.kind, ApprovalKind.attendance);
      expect(row.detail, '12');
    });

    test('overtime carries the day and the hours claimed for it', () {
      final row = PendingApproval.overtime({
        'id': 'c',
        'employeeName': 'Sara H',
        'type': 'Weekday',
        'overtimeDate': '2026-10-12',
        'requestedHours': 3,
        'createdAt': '2026-10-01T09:00:00+00:00',
      }, day, hours);

      expect(row.kind, ApprovalKind.overtime);
      expect(row.detail, '12 · 3 ساعات');
    });

    test('a whole number of hours drops its trailing zero', () {
      // The API answers 2.0 for two hours. Printed as it arrives it reads like a defect, and the
      // second decimal is never anything but zero.
      final whole = PendingApproval.overtime({
        'id': 'c',
        'employeeName': 'Sara H',
        'type': 'Unplanned',
        'overtimeDate': '2026-10-12',
        'requestedHours': 2.0,
        'createdAt': '2026-10-01T09:00:00+00:00',
      }, day, hours);

      expect(whole.detail, '12 · ساعتان');
    });

    test('half an hour keeps its decimal, because it is a real claim', () {
      final half = PendingApproval.overtime({
        'id': 'c',
        'employeeName': 'Sara H',
        'type': 'Unplanned',
        'overtimeDate': '2026-10-12',
        'requestedHours': 2.5,
        'createdAt': '2026-10-01T09:00:00+00:00',
      }, day, hours);

      expect(half.detail, '12 · 2.5 ساعة');
    });

    group('a shift swap', () {
      Map<String, dynamic> swap({String type = 'Swap', Object? targetDate = '2026-10-15'}) => {
            'id': 'd',
            'type': type,
            'requesterEmployeeName': 'Sara H',
            'requesterEntryDate': '2026-10-12',
            'requesterShiftName': 'Day 12h',
            'targetEmployeeName': 'Layla M',
            'targetEntryDate': targetDate,
            'targetShiftName': targetDate == null ? null : 'Night 12h',
            'reason': 'Exam',
            'createdAt': '2026-10-01T09:00:00+00:00',
          };

      test('is filed under whoever asked, not whoever is asked', () {
        final row = PendingApproval.shiftSwap(swap(), day);

        expect(row.kind, ApprovalKind.shiftSwap);
        expect(row.employeeName, 'Sara H');
        expect(row.counterpartyName, 'Layla M');
      });

      test('names both shifts, because that is the comparison being approved', () {
        final row = PendingApproval.shiftSwap(swap(), day);

        expect(row.detail, '12 · Day 12h');
        expect(row.counterpartyShift, '15 · Night 12h');
      });

      test('a handover has no shift coming back, and does not invent one', () {
        // Someone giving their shift away gets nothing in exchange. A blank "· " where the
        // returned shift would be reads as missing data rather than as the point of the request.
        final row = PendingApproval.shiftSwap(swap(type: 'Offer', targetDate: null), day);

        expect(row.counterpartyName, 'Layla M');
        expect(row.counterpartyShift, isNull);
      });

      test('keeps the type as the wire spells it, for the screen to translate', () {
        expect(PendingApproval.shiftSwap(swap(type: 'Pickup'), day).headline, 'Pickup');
      });
    });
  });

  group('parseWhen', () {
    test('reads the timestamps the API sends', () {
      expect(parseWhen('2026-09-27T09:36:08.689631+00:00'), isNotNull);
    });

    test('is null for a missing or unreadable value rather than throwing', () {
      expect(parseWhen(null), isNull);
      expect(parseWhen('not a date'), isNull);
    });
  });
}
