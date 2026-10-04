import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/home/ess_models.dart';

void main() {
  group('essRows', () {
    test('reads a bare array, which is what leave balances and rosters answer', () {
      expect(essRows([
        {'id': 'a'},
        {'id': 'b'},
      ]).length, 2);
    });

    test('reads a paged envelope, which is what credentials answer', () {
      expect(
        essRows({
          'items': [
            {'id': 'a'}
          ],
          'totalCount': 1,
        }).single['id'],
        'a',
      );
    });

    test('treats anything else as empty rather than throwing', () {
      expect(essRows(null), isEmpty);
      expect(essRows('nonsense'), isEmpty);
      expect(essRows({'totalCount': 0}), isEmpty);
    });
  });

  group('parseApiTime', () {
    test('reads the HH:mm:ss the API sends', () {
      expect(parseApiTime('07:00:00'), const Duration(hours: 7));
      expect(parseApiTime('19:30:00'), const Duration(hours: 19, minutes: 30));
    });

    test('gives up quietly on anything it cannot read', () {
      expect(parseApiTime(null), isNull);
      expect(parseApiTime('07'), isNull);
      expect(parseApiTime('ab:cd'), isNull);
    });
  });

  group('RosterEntry', () {
    Map<String, dynamic> entry({
      String start = '07:00:00',
      String end = '19:00:00',
      bool crossesMidnight = false,
    }) =>
        {
          'entryDate': '2026-09-27',
          'shiftName': 'Day 12h',
          'shiftStartTime': start,
          'shiftEndTime': end,
          'shiftCrossesMidnight': crossesMidnight,
        };

    test('reads the shape the roster endpoint returns', () {
      final parsed = RosterEntry.fromJson(entry())!;

      expect(parsed.date, DateTime(2026, 9, 27));
      expect(parsed.shiftName, 'Day 12h');
      expect(parsed.length, const Duration(hours: 12));
    });

    test('a night shift that wraps past midnight is 12 hours, not minus 12', () {
      final night = RosterEntry.fromJson(
        entry(start: '19:00:00', end: '07:00:00', crossesMidnight: true),
      )!;

      expect(night.length, const Duration(hours: 12));
    });

    test('a wrapping shift is measured correctly even if the flag is not set', () {
      final night = RosterEntry.fromJson(entry(start: '22:00:00', end: '06:00:00'))!;

      expect(night.length, const Duration(hours: 8));
    });

    test('is dropped rather than guessed at when it carries no date', () {
      expect(RosterEntry.fromJson({'shiftName': 'Day 12h'}), isNull);
    });

    test('survives a shift with no times on it', () {
      final parsed = RosterEntry.fromJson({'entryDate': '2026-09-27', 'shiftName': 'Day 12h'})!;

      expect(parsed.length, isNull);
      expect(parsed.shiftName, 'Day 12h');
    });
  });

  group('EmployeeCredential.daysUntilExpiry', () {
    EmployeeCredential on(String expiry) =>
        EmployeeCredential.fromJson({'credentialNumber': 'RN-1', 'expiryDate': expiry})!;

    test('counts whole days from today', () {
      expect(on('2026-10-08').daysUntilExpiry(DateTime(2026, 9, 26)), 12);
    });

    test('is zero on the day it expires, whatever the time of day', () {
      expect(on('2026-09-26').daysUntilExpiry(DateTime(2026, 9, 26, 23, 59)), 0);
    });

    test('goes negative once it has lapsed', () {
      expect(on('2026-09-20').daysUntilExpiry(DateTime(2026, 9, 26)), -6);
    });

    test('is null when nothing expires', () {
      final forever = EmployeeCredential.fromJson({'credentialNumber': 'RN-1'})!;

      expect(forever.daysUntilExpiry(DateTime(2026, 9, 26)), isNull);
    });
  });

  group('westernDigits', () {
    test('rewrites the Arabic-Indic digits intl produces for an Arabic locale', () {
      expect(westernDigits('٠٧:٠٠ — ١٩:٠٠'), '07:00 — 19:00');
    });

    test('leaves letters and Western digits alone', () {
      expect(westernDigits('12 يومًا'), '12 يومًا');
    });
  });

  group('formatTimeOfDay', () {
    test('pads to HH:mm', () {
      expect(formatTimeOfDay(const Duration(hours: 7)), '07:00');
      expect(formatTimeOfDay(const Duration(hours: 19, minutes: 30)), '19:30');
    });

    test('wraps rather than printing a 25th hour', () {
      expect(formatTimeOfDay(const Duration(hours: 25, minutes: 5)), '01:05');
    });
  });

  group('EssProfile.displayName', () {
    test('prefers the Arabic name on file for an Arabic reader', () {
      final profile = EssProfile.fromJson({'fullName': 'Noura K', 'arabicFullName': 'نورة ك.'});

      expect(profile.displayName('ar'), 'نورة ك.');
      expect(profile.displayName('en'), 'Noura K');
    });

    test('falls back rather than showing an empty name', () {
      final profile = EssProfile.fromJson({'fullName': 'Noura K', 'arabicFullName': ''});

      expect(profile.displayName('ar'), 'Noura K');
    });
  });

  group('a leave balance', () {
    LeaveBalance balance({String? arabic}) => LeaveBalance.fromJson({
          'leaveTypeId': 'lt-1',
          'leaveTypeName': 'Annual Leave',
          'leaveTypeArabicName': arabic,
          'remainingBalance': 14,
        });

    test('is named in the reading language on the home card', () {
      // The home screen reads one balance and no catalog, so the name has to travel on the row --
      // without it the one Arabic screen on the phone says "Annual Leave".
      expect(balance(arabic: 'إجازة سنوية').displayName('ar'), 'إجازة سنوية');
    });

    test('falls back to the English name for a type nobody has named in Arabic', () {
      expect(balance().displayName('ar'), 'Annual Leave');
      expect(balance(arabic: '').displayName('ar'), 'Annual Leave');
    });

    test('shows the English name in English whatever Arabic is on file', () {
      expect(balance(arabic: 'إجازة سنوية').displayName('en'), 'Annual Leave');
    });
  });
}
