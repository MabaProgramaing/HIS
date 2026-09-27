import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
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
}

/// What the employee has on file, as loaded. The editing copy lives in the screen's own state so
/// a half-made change is never mistaken for something that was submitted.
final myPreferencesProvider = FutureProvider.autoDispose<SchedulingPreferences>(
  (ref) => ref.watch(preferencesRepositoryProvider).mine(),
);

/// The fortnight the screen offers, starting today. The API has no notion of a period or a
/// deadline -- it holds one set per employee, replaced whole -- so this window is the screen's
/// own framing, not something the server enforces.
const preferenceWindowDays = 14;

List<DateTime> preferenceWindow(DateTime now) {
  final today = DateTime(now.year, now.month, now.day);
  return List.generate(preferenceWindowDays, (i) => today.add(Duration(days: i)));
}
