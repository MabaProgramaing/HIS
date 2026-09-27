import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/approvals/approval_models.dart';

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
