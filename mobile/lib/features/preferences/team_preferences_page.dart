import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../core/network/api_client.dart';
import '../../l10n/app_localizations.dart';
import '../../app/theme.dart';
import '../../app/ui.dart';
import '../home/ess_models.dart';
import 'preference_models.dart';

/// Spec §162's other half: what a planner sees before building a roster.
///
/// The org unit comes from the manager's own team rosters rather than being asked for, because the
/// endpoint that lists preferences takes a unit id and a manager has no way to type one. An
/// employee who has submitted nothing is still listed -- knowing who has not answered is most of
/// the value of looking at all.
class TeamPreferencesPage extends ConsumerWidget {
  static const path = '/team-preferences';

  const TeamPreferencesPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;

    return AsyncScreen<List<TeamPreferenceRow>>(
      title: l10n.teamPreferencesTitle,
      provider: teamPreferencesProvider,
      emptyWhen: (rows) => rows.isEmpty,
      emptyMessage: l10n.teamPreferencesEmpty,
      builder: (context, rows) => CardList(
        itemCount: rows.length,
        itemBuilder: (context, index) => _TeamMemberCard(row: rows[index]),
      ),
    );
  }
}



class _TeamMemberCard extends StatelessWidget {
  const _TeamMemberCard({required this.row});

  final TeamPreferenceRow row;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();
    final submitted = row.preferences.isSubmitted;

    return AppCard(
      child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    ltrIsolate(row.employeeName),
                    style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
                  ),
                ),
                StatusChip(
                  label: submitted ? l10n.preferencesOnFile : l10n.preferencesNotSubmitted,
                  tone: submitted ? StatusTone.positive : StatusTone.warning,
                ),
              ],
            ),
            if (submitted) ...[
              const SizedBox(height: Gap.md),
              if (row.preferences.unavailableDates.isNotEmpty)
                _Line(
                  label: l10n.unavailableLegend,
                  value: _ranges(row.preferences, language),
                ),
              if (row.preferences.preferredDaysOff.isNotEmpty)
                _Line(
                  label: l10n.preferredDaysOffTitle,
                  value: _weekdays(row.preferences.preferredDaysOff, l10n),
                ),
            ],
          ],
        ),
    );
  }

  /// Shown as the ranges the API stores, not as a count: "30 Sep - 2 Oct" is what a planner needs
  /// to compare against the roster they are about to build.
  String _ranges(SchedulingPreferences preferences, String language) {
    final format = DateFormat.MMMd(language);
    return preferences
        .toUnavailablePeriods()
        .map((period) {
          final start = DateTime.parse(period['startDate'] as String);
          final end = DateTime.parse(period['endDate'] as String);
          // Not isolated: a formatted date is locale text -- "30 سبتمبر" is Arabic, and forcing
          // it left-to-right takes the month name apart. The isolate belongs on runs that are
          // purely numeric or purely Latin, which these are not.
          final text = start == end
              ? format.format(start)
              : '${format.format(start)} — ${format.format(end)}';
          return westernDigits(text);
        })
        .join('، ');
  }

  String _weekdays(Set<int> days, AppLocalizations l10n) {
    final names = <int, String>{
      DateTime.monday: l10n.weekdayMon,
      DateTime.tuesday: l10n.weekdayTue,
      DateTime.wednesday: l10n.weekdayWed,
      DateTime.thursday: l10n.weekdayThu,
      DateTime.friday: l10n.weekdayFri,
      DateTime.saturday: l10n.weekdaySat,
      DateTime.sunday: l10n.weekdaySun,
    };
    final sorted = days.toList()..sort();
    return sorted.map((day) => names[day] ?? '').join('، ');
  }
}

class _Line extends StatelessWidget {
  const _Line({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.only(bottom: 4),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: 92,
            child: Text(
              label,
              style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
            ),
          ),
          Expanded(child: Text(value, style: theme.textTheme.bodyMedium)),
        ],
      ),
    );
  }
}

/// One row of the planner's list.
class TeamPreferenceRow {
  const TeamPreferenceRow({required this.employeeName, required this.preferences});

  final String employeeName;
  final SchedulingPreferences preferences;
}

/// Resolves the unit from the manager's own team rosters, then reads that unit's preferences.
/// Returns empty rather than failing when the manager has no team roster to point at -- which is
/// what someone with no direct reports has.
final teamPreferencesProvider = FutureProvider.autoDispose<List<TeamPreferenceRow>>((ref) async {
  final dio = ref.watch(apiClientProvider);

  final periods = await dio.get<dynamic>('/hr/mss/team/roster/periods');
  final unitIds = essRows(periods.data)
      .map((row) => row['orgUnitId'] as String?)
      .nonNulls
      .toSet();

  final rows = <String, TeamPreferenceRow>{};
  for (final unitId in unitIds) {
    final response = await dio.get<dynamic>('/hr/employee-preferences/by-org-unit/$unitId');
    for (final row in essRows(response.data)) {
      final id = row['employeeId'] as String?;
      if (id == null) continue;
      rows[id] = TeamPreferenceRow(
        employeeName: (row['employeeName'] as String?) ?? '',
        preferences: SchedulingPreferences.fromJson(row),
      );
    }
  }

  final list = rows.values.toList()
    ..sort((a, b) => a.employeeName.compareTo(b.employeeName));
  return list;
});
