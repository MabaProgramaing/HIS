import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
import '../home/ess_models.dart';
import 'preference_models.dart';

final preferencesRepositoryProvider = Provider<PreferencesRepository>(
  (ref) => PreferencesRepository(ref.watch(apiClientProvider)),
);

/// Spec §162's two calls. A submission replaces the whole set rather than diffing it, which is
/// what the API does too -- so the screen always sends everything it is currently showing.
class PreferencesRepository {
  PreferencesRepository(this._dio);

  final Dio _dio;

  Future<SchedulingPreferences> mine() async {
    final response = await _dio.get<dynamic>('/hr/ess/preferences');
    return SchedulingPreferences.fromJson((response.data as Map).cast<String, dynamic>());
  }

  Future<void> submit(SchedulingPreferences preferences) =>
      _dio.put<dynamic>('/hr/ess/preferences', data: preferences.toJson());

  /// The shifts and departments a preference can name. Scoped server-side to the caller's own
  /// facility, so there is nothing to pass and nothing to leak.
  Future<SchedulingOptions> options() async {
    final response = await _dio.get<dynamic>('/hr/ess/lookups/scheduling-options');
    final json = (response.data as Map).cast<String, dynamic>();

    return SchedulingOptions(
      shifts: essRows(json['shifts'])
          .map((s) => NamedOption(
                id: '${s['id']}',
                label: '${s['name'] ?? s['code'] ?? ''}',
                detail: _shiftTimes(s),
              ))
          .toList(),
      departments: essRows(json['departments'])
          .map((u) => NamedOption(id: '${u['id']}', label: '${u['name'] ?? u['code'] ?? ''}'))
          .toList(),
    );
  }

  static String? _shiftTimes(Map<String, dynamic> shift) {
    final start = parseApiTime(shift['startTime'] as String?);
    final end = parseApiTime(shift['endTime'] as String?);
    if (start == null || end == null) return null;
    return ltrIsolate('${formatTimeOfDay(start)} — ${formatTimeOfDay(end)}');
  }
}

/// A choice the employee can make, as the picker needs it: something to show and an id to submit.
class NamedOption {
  const NamedOption({required this.id, required this.label, this.detail});

  final String id;
  final String label;
  final String? detail;
}

class SchedulingOptions {
  const SchedulingOptions({required this.shifts, required this.departments});

  final List<NamedOption> shifts;
  final List<NamedOption> departments;

  bool get isEmpty => shifts.isEmpty && departments.isEmpty;
}

/// What the employee has on file, as loaded. The editing copy lives in the screen's own state so
/// a half-made change is never mistaken for something that was submitted.
final myPreferencesProvider = FutureProvider.autoDispose<SchedulingPreferences>(
  (ref) => ref.watch(preferencesRepositoryProvider).mine(),
);

final schedulingOptionsProvider = FutureProvider.autoDispose<SchedulingOptions>(
  (ref) => ref.watch(preferencesRepositoryProvider).options(),
);

/// The fortnight the screen offers, starting today. The API has no notion of a period or a
/// deadline -- it holds one set per employee, replaced whole -- so this window is the screen's
/// own framing, not something the server enforces.
const preferenceWindowDays = 14;

List<DateTime> preferenceWindow(DateTime now) {
  final today = DateTime(now.year, now.month, now.day);
  return List.generate(preferenceWindowDays, (i) => today.add(Duration(days: i)));
}
