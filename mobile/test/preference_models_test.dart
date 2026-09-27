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
