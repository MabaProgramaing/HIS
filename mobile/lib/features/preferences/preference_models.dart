import '../home/ess_models.dart';

/// Spec §162's scheduling preferences, in the shape the API actually stores them.
///
/// Worth knowing before reading the screen: the API keeps *dates* for unavailability and
/// *weekdays* for preferred days off. They are different kinds of answer -- "I cannot work the
/// 3rd and 4th" against "I would rather not work Fridays" -- and the screen asks them separately
/// because collapsing either into the other would record something the employee did not say.
class SchedulingPreferences {
  const SchedulingPreferences({
    required this.unavailableDates,
    required this.preferredDaysOff,
    required this.preferredShiftIds,
    required this.preferredOrgUnitId,
    this.submittedAt,
  });

  const SchedulingPreferences.empty()
      : unavailableDates = const {},
        preferredDaysOff = const {},
        preferredShiftIds = const [],
        preferredOrgUnitId = null,
        submittedAt = null;

  /// Held as individual days because that is what the employee taps; [toUnavailablePeriods]
  /// folds runs of them back into the ranges the API stores.
  final Set<DateTime> unavailableDates;

  /// 1 = Monday ... 7 = Sunday, matching DateTime's own weekday numbering.
  final Set<int> preferredDaysOff;

  final List<String> preferredShiftIds;
  final String? preferredOrgUnitId;

  /// When the employee last sent this in, straight from the API. The screen used to infer it from
  /// whether anything was stored, which could not tell "never answered" from "answered, and the
  /// answer is no constraints" -- and those are different things to whoever is chasing people
  /// before a roster goes out.
  final DateTime? submittedAt;

  bool get isSubmitted => submittedAt != null;

  bool get isEmpty =>
      unavailableDates.isEmpty &&
      preferredDaysOff.isEmpty &&
      preferredShiftIds.isEmpty &&
      preferredOrgUnitId == null;

  SchedulingPreferences toggleDate(DateTime date) {
    final next = Set<DateTime>.from(unavailableDates);
    if (!next.remove(date)) next.add(date);
    return copyWith(unavailableDates: next);
  }

  SchedulingPreferences toggleWeekday(int weekday) {
    final next = Set<int>.from(preferredDaysOff);
    if (!next.remove(weekday)) next.add(weekday);
    return copyWith(preferredDaysOff: next);
  }

  /// One shift at a time. The API stores a list, and the designs ask a single question -- "which
  /// shift would you rather work" -- so the screen asks that and sends a list of one.
  SchedulingPreferences withShift(String? shiftId) => SchedulingPreferences(
        unavailableDates: unavailableDates,
        preferredDaysOff: preferredDaysOff,
        preferredShiftIds: shiftId == null ? const [] : [shiftId],
        preferredOrgUnitId: preferredOrgUnitId,
      );

  SchedulingPreferences withDepartment(String? orgUnitId) => SchedulingPreferences(
        unavailableDates: unavailableDates,
        preferredDaysOff: preferredDaysOff,
        preferredShiftIds: preferredShiftIds,
        preferredOrgUnitId: orgUnitId,
      );

  String? get preferredShiftId => preferredShiftIds.firstOrNull;

  SchedulingPreferences copyWith({
    Set<DateTime>? unavailableDates,
    Set<int>? preferredDaysOff,
  }) =>
      SchedulingPreferences(
        unavailableDates: unavailableDates ?? this.unavailableDates,
        preferredDaysOff: preferredDaysOff ?? this.preferredDaysOff,
        preferredShiftIds: preferredShiftIds,
        preferredOrgUnitId: preferredOrgUnitId,
      );

  factory SchedulingPreferences.fromJson(Map<String, dynamic> json) {
    final dates = <DateTime>{};
    for (final period in (json['unavailablePeriods'] as List<dynamic>? ?? const [])) {
      if (period is! Map) continue;
      final start = DateTime.tryParse('${period['startDate']}');
      final end = DateTime.tryParse('${period['endDate']}') ?? start;
      if (start == null || end == null) continue;
      for (var day = start; !day.isAfter(end); day = day.add(const Duration(days: 1))) {
        dates.add(DateTime(day.year, day.month, day.day));
      }
    }

    return SchedulingPreferences(
      unavailableDates: dates,
      preferredDaysOff: (json['preferredDaysOff'] as List<dynamic>? ?? const [])
          .map((day) => weekdayFromApi('$day'))
          .nonNulls
          .toSet(),
      preferredShiftIds:
          (json['preferredShiftIds'] as List<dynamic>? ?? const []).map((id) => '$id').toList(),
      preferredOrgUnitId: json['preferredOrgUnitId'] as String?,
      submittedAt: DateTime.tryParse('${json['submittedAt']}'),
    );
  }

  /// Consecutive days become one period, which is both what the API models and what a planner
  /// reading "3 - 5 October" rather than three separate rows would rather see.
  List<Map<String, dynamic>> toUnavailablePeriods() {
    final sorted = unavailableDates.toList()..sort();
    final periods = <Map<String, dynamic>>[];

    for (final date in sorted) {
      final last = periods.isEmpty ? null : periods.last;
      final lastEnd = last == null ? null : DateTime.parse(last['endDate'] as String);

      if (lastEnd != null && date.difference(lastEnd).inDays == 1) {
        last!['endDate'] = _apiDate(date);
      } else {
        periods.add({'startDate': _apiDate(date), 'endDate': _apiDate(date), 'reason': null});
      }
    }
    return periods;
  }

  Map<String, dynamic> toJson() => {
        'preferredShiftIds': preferredShiftIds,
        'unavailablePeriods': toUnavailablePeriods(),
        'preferredDaysOff': preferredDaysOff.map(weekdayToApi).toList(),
        'preferredOrgUnitId': preferredOrgUnitId,
      };
}

const _apiWeekdays = <String>[
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
  'Sunday',
];

/// The API speaks .NET's DayOfWeek names; DateTime speaks 1-7 from Monday. Neither is wrong, so
/// the translation lives here rather than being spread through the screen.
String weekdayToApi(int weekday) => _apiWeekdays[(weekday - 1) % 7];

int? weekdayFromApi(String name) {
  final index = _apiWeekdays.indexOf(name);
  return index < 0 ? null : index + 1;
}

String _apiDate(DateTime date) =>
    '${date.year.toString().padLeft(4, '0')}-'
    '${date.month.toString().padLeft(2, '0')}-'
    '${date.day.toString().padLeft(2, '0')}';

/// Re-exported so the screen has one import for the helpers it shares with the home screen.
String preferencesWesternDigits(String value) => westernDigits(value);
