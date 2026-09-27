import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/preferences/preference_models.dart';

void main() {
  SchedulingPreferences withDates(List<DateTime> dates) =>
      const SchedulingPreferences.empty().copyWith(unavailableDates: dates.toSet());

  group('toUnavailablePeriods', () {
    test('a lone day becomes a period that starts and ends on it', () {
      final periods = withDates([DateTime(2026, 10, 3)]).toUnavailablePeriods();

      expect(periods, [
        {'startDate': '2026-10-03', 'endDate': '2026-10-03', 'reason': null}
      ]);
    });

    test('consecutive days collapse into one range', () {
      final periods = withDates([
        DateTime(2026, 10, 3),
        DateTime(2026, 10, 4),
        DateTime(2026, 10, 5),
      ]).toUnavailablePeriods();

      expect(periods.single['startDate'], '2026-10-03');
      expect(periods.single['endDate'], '2026-10-05');
    });

    test('a gap starts a new range rather than swallowing the day between', () {
      final periods = withDates([
        DateTime(2026, 10, 3),
        DateTime(2026, 10, 4),
        DateTime(2026, 10, 7),
      ]).toUnavailablePeriods();

      expect(periods.length, 2);
      expect(periods[0], containsPair('endDate', '2026-10-04'));
      expect(periods[1], containsPair('startDate', '2026-10-07'));
    });

    test('folds runs whatever order the days were tapped in', () {
      final periods = withDates([
        DateTime(2026, 10, 5),
        DateTime(2026, 10, 3),
        DateTime(2026, 10, 4),
      ]).toUnavailablePeriods();

      expect(periods.length, 1);
      expect(periods.single['startDate'], '2026-10-03');
    });

    test('spans a month boundary, where day arithmetic is easiest to get wrong', () {
      final periods = withDates([
        DateTime(2026, 10, 31),
        DateTime(2026, 11, 1),
      ]).toUnavailablePeriods();

      expect(periods.length, 1);
      expect(periods.single['endDate'], '2026-11-01');
    });

    test('pads single digits, because the API reads dates strictly', () {
      final periods = withDates([DateTime(2026, 1, 5)]).toUnavailablePeriods();

      expect(periods.single['startDate'], '2026-01-05');
    });
  });

  group('round trip', () {
    test('a range read back from the API expands to the days it covers', () {
      final parsed = SchedulingPreferences.fromJson({
        'unavailablePeriods': [
          {'startDate': '2026-10-03', 'endDate': '2026-10-05', 'reason': null}
        ],
        'preferredDaysOff': ['Friday', 'Saturday'],
        'preferredShiftIds': <String>[],
        'preferredOrgUnitId': null,
      });

      expect(parsed.unavailableDates, {
        DateTime(2026, 10, 3),
        DateTime(2026, 10, 4),
        DateTime(2026, 10, 5),
      });
      expect(parsed.preferredDaysOff, {DateTime.friday, DateTime.saturday});
    });

    test('what comes back re-serialises to what was sent', () {
      final sent = const SchedulingPreferences.empty()
          .copyWith(unavailableDates: {DateTime(2026, 10, 3), DateTime(2026, 10, 4)})
          .toggleWeekday(DateTime.friday);

      final returned = SchedulingPreferences.fromJson(sent.toJson());

      expect(returned.toJson(), sent.toJson());
    });

    test('survives an empty set, which is what a new employee has', () {
      final parsed = SchedulingPreferences.fromJson({
        'unavailablePeriods': <dynamic>[],
        'preferredDaysOff': <dynamic>[],
        'preferredShiftIds': <dynamic>[],
        'preferredOrgUnitId': null,
      });

      expect(parsed.isEmpty, isTrue);
      expect(parsed.toUnavailablePeriods(), isEmpty);
    });
  });

  group('submitted', () {
    Map<String, dynamic> payload({String? submittedAt}) => {
          'unavailablePeriods': <dynamic>[],
          'preferredDaysOff': <dynamic>[],
          'preferredShiftIds': <dynamic>[],
          'preferredOrgUnitId': null,
          'submittedAt': submittedAt,
        };

    test('an employee who answered "no constraints" counts as submitted', () {
      // The distinction the old inference could not make: an empty set that was sent in is not
      // the same as never having been asked.
      final answered = SchedulingPreferences.fromJson(payload(submittedAt: '2026-09-27T22:08:59+00:00'));

      expect(answered.isEmpty, isTrue);
      expect(answered.isSubmitted, isTrue);
    });

    test('one who never answered does not', () {
      expect(SchedulingPreferences.fromJson(payload()).isSubmitted, isFalse);
    });

    test('an unreadable timestamp reads as never submitted rather than throwing', () {
      expect(SchedulingPreferences.fromJson(payload(submittedAt: 'not a date')).isSubmitted, isFalse);
    });
  });

  group('weekday names', () {
    test('translate both ways between DateTime numbering and the API', () {
      expect(weekdayToApi(DateTime.monday), 'Monday');
      expect(weekdayToApi(DateTime.sunday), 'Sunday');
      expect(weekdayFromApi('Sunday'), DateTime.sunday);
      expect(weekdayFromApi('Monday'), DateTime.monday);
    });

    test('an unknown name is dropped rather than mapped to the wrong day', () {
      expect(weekdayFromApi('Someday'), isNull);
    });
  });

  group('shift and department', () {
    test('a chosen shift is submitted as the list of one the API stores', () {
      final picked = const SchedulingPreferences.empty().withShift('shift-1');

      expect(picked.preferredShiftId, 'shift-1');
      expect(picked.toJson()['preferredShiftIds'], ['shift-1']);
    });

    test('clearing the shift sends an empty list, not a null in one', () {
      final cleared = const SchedulingPreferences.empty().withShift('shift-1').withShift(null);

      expect(cleared.preferredShiftId, isNull);
      expect(cleared.toJson()['preferredShiftIds'], isEmpty);
    });

    test('picking a shift leaves the dates and weekdays alone', () {
      final both = const SchedulingPreferences.empty()
          .toggleDate(DateTime(2026, 10, 3))
          .toggleWeekday(DateTime.friday)
          .withShift('shift-1')
          .withDepartment('unit-1');

      expect(both.unavailableDates, hasLength(1));
      expect(both.preferredDaysOff, {DateTime.friday});
      expect(both.preferredOrgUnitId, 'unit-1');
    });

    test('a set with only a department on it is not empty', () {
      expect(const SchedulingPreferences.empty().withDepartment('unit-1').isEmpty, isFalse);
    });

    test('reads both back from what the API returns', () {
      final parsed = SchedulingPreferences.fromJson({
        'unavailablePeriods': <dynamic>[],
        'preferredDaysOff': <dynamic>[],
        'preferredShiftIds': ['shift-1'],
        'preferredOrgUnitId': 'unit-1',
      });

      expect(parsed.preferredShiftId, 'shift-1');
      expect(parsed.preferredOrgUnitId, 'unit-1');
    });
  });

  group('toggling', () {
    test('a second tap clears the day', () {
      final once = const SchedulingPreferences.empty().toggleDate(DateTime(2026, 10, 3));
      final twice = once.toggleDate(DateTime(2026, 10, 3));

      expect(once.unavailableDates, hasLength(1));
      expect(twice.unavailableDates, isEmpty);
    });

    test('weekdays toggle independently of dates', () {
      final both = const SchedulingPreferences.empty()
          .toggleDate(DateTime(2026, 10, 3))
          .toggleWeekday(DateTime.friday);

      expect(both.unavailableDates, hasLength(1));
      expect(both.preferredDaysOff, {DateTime.friday});
      expect(both.isEmpty, isFalse);
    });
  });
}
