import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/service_breaks/service_breaks_controller.dart';

void main() {
  Map<String, dynamic> json({
    String start = '2026-10-01',
    String? end = '2026-10-31',
    bool seniority = false,
    bool leave = false,
    bool benefits = false,
    bool endOfService = false,
  }) =>
      {
        'breakStart': start,
        'breakEnd': end,
        'reason': 'Approved unpaid leave',
        'countsAgainstSeniority': seniority,
        'countsAgainstLeave': leave,
        'countsAgainstBenefits': benefits,
        'countsAgainstEndOfService': endOfService,
      };

  group('length', () {
    test('counts both ends, so a single day is one day', () {
      final oneDay = ServiceBreak.fromJson(json(start: '2026-10-01', end: '2026-10-01'))!;

      expect(oneDay.days, 1);
    });

    test('measures a whole month correctly', () {
      expect(ServiceBreak.fromJson(json())!.days, 31);
    });

    test('spans a month boundary', () {
      final across = ServiceBreak.fromJson(json(start: '2026-10-30', end: '2026-11-02'))!;

      expect(across.days, 4);
    });

    test('is unknown while the break is still open', () {
      expect(ServiceBreak.fromJson(json(end: null))!.days, isNull);
    });
  });

  group('effects', () {
    test('reads the four flags the API stores', () {
      final all = ServiceBreak.fromJson(
        json(seniority: true, leave: true, benefits: true, endOfService: true),
      )!;

      expect(all.effects, BreakEffect.values.toSet());
    });

    test('an unflagged break interrupts nothing', () {
      expect(ServiceBreak.fromJson(json())!.effects, isEmpty);
    });

    test('reads exactly the flags that are set, not the ones next to them', () {
      final gratuityOnly = ServiceBreak.fromJson(json(endOfService: true))!;

      expect(gratuityOnly.effects, {BreakEffect.endOfService});
    });
  });

  group('presets', () {
    test('a rehire interrupts all four, which is what the designs name it for', () {
      expect(breakPresets['rehire'], BreakEffect.values.toSet());
    });

    test('unpaid leave stops benefits and gratuity but leaves seniority alone', () {
      expect(breakPresets['unpaidLeave'], {BreakEffect.benefits, BreakEffect.endOfService});
    });

    test('every preset is a subset of the four real flags', () {
      for (final preset in breakPresets.values) {
        expect(preset.difference(BreakEffect.values.toSet()), isEmpty);
      }
    });
  });

  test('only the gratuity flag is wired into a calculation today', () {
    // Guards the screen's central claim. If a later build teaches leave accrual or seniority to
    // read their flag, this fails and the label that says "recorded only" has to be revisited.
    expect(effectsThatBite, {BreakEffect.endOfService});
  });

  test('is dropped rather than guessed at when it carries no start date', () {
    expect(ServiceBreak.fromJson({'reason': 'x'}), isNull);
  });
}
