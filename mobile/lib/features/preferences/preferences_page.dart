import '../../app/app_nav_bar.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../../app/ui.dart';
import '../home/ess_models.dart';
import 'preference_models.dart';
import 'preferences_controller.dart';

/// Spec §162, the employee half. The submit side has existed in the API all along and nothing has
/// ever displayed it, so until now a preference could be recorded but never seen or changed.
///
/// The screen asks two separate questions because the API stores two separate answers: particular
/// dates someone cannot work, and weekdays they would rather have off. Folding the second into the
/// first would file "I would rather not work Fridays" as "I am unavailable on the 3rd", which is a
/// stronger claim than the employee made.
class PreferencesPage extends ConsumerStatefulWidget {
  static const path = '/preferences';

  const PreferencesPage({super.key});

  @override
  ConsumerState<PreferencesPage> createState() => _PreferencesPageState();
}

class _PreferencesPageState extends ConsumerState<PreferencesPage> {
  SchedulingPreferences? _editing;
  bool _submitting = false;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final loaded = ref.watch(myPreferencesProvider);

    return Scaffold(
      appBar: AppBar(title: Text(l10n.preferencesTitle)),
      bottomNavigationBar: const AppNavBar(),
      body: loaded.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (_, __) => _Retry(onRetry: () => ref.invalidate(myPreferencesProvider)),
        data: (onFile) {
          final current = _editing ?? onFile;
          return _Editor(
            preferences: current,
            onFile: onFile,
            submitting: _submitting,
            onChanged: (next) => setState(() => _editing = next),
            onSubmit: () => _submit(current),
          );
        },
      ),
    );
  }

  Future<void> _submit(SchedulingPreferences preferences) async {
    final l10n = AppLocalizations.of(context)!;
    setState(() => _submitting = true);

    String message;
    try {
      await ref.read(preferencesRepositoryProvider).submit(preferences);
      ref.invalidate(myPreferencesProvider);
      message = l10n.preferencesSubmitted;
      _editing = null;
    } catch (_) {
      message = l10n.preferencesSubmitFailed;
    }

    if (!mounted) return;
    setState(() => _submitting = false);
    ScaffoldMessenger.of(context)
      ..clearSnackBars()
      ..showSnackBar(SnackBar(content: Text(message)));
  }
}

class _Retry extends StatelessWidget {
  const _Retry({required this.onRetry});

  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    return ListView(
      padding: const EdgeInsets.fromLTRB(24, 80, 24, 24),
      children: [
        Text(l10n.loadFailed, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: Gap.lg),
        Center(child: OutlinedButton(onPressed: onRetry, child: Text(l10n.retry))),
      ],
    );
  }
}

class _Editor extends ConsumerWidget {
  const _Editor({
    required this.preferences,
    required this.onFile,
    required this.submitting,
    required this.onChanged,
    required this.onSubmit,
  });

  final SchedulingPreferences preferences;
  final SchedulingPreferences onFile;
  final bool submitting;
  final ValueChanged<SchedulingPreferences> onChanged;
  final VoidCallback onSubmit;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);

    return ListView(
      padding: Shape.listPadding,
      children: [
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: StatusChip(
            label: onFile.isSubmitted ? l10n.preferencesOnFile : l10n.preferencesNotSubmitted,
            tone: onFile.isSubmitted ? StatusTone.positive : StatusTone.neutral,
          ),
        ),
        const SizedBox(height: Gap.lg),
        _SectionHeader(title: l10n.unavailableDaysTitle, hint: l10n.unavailableDaysHint),
        const SizedBox(height: Gap.md),
        _DateGrid(
          preferences: preferences,
          onToggle: (date) => onChanged(preferences.toggleDate(date)),
        ),
        const SizedBox(height: Gap.xl),
        _OptionPickers(preferences: preferences, onChanged: onChanged),
        const SizedBox(height: Gap.xl),
        _SectionHeader(title: l10n.preferredDaysOffTitle, hint: l10n.preferredDaysOffHint),
        const SizedBox(height: Gap.md),
        _WeekdayChips(
          selected: preferences.preferredDaysOff,
          onToggle: (weekday) => onChanged(preferences.toggleWeekday(weekday)),
        ),
        const SizedBox(height: Gap.xl),
        Text(
          l10n.preferencesSummary(
            preferences.unavailableDates.length,
            preferences.preferredDaysOff.length,
          ),
          style: theme.textTheme.bodyMedium?.copyWith(fontWeight: FontWeight.w600),
        ),
        const SizedBox(height: Gap.sm),
        Text(
          l10n.preferencesNotAnApproval,
          style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
        ),
        const SizedBox(height: Gap.xl),
        FilledButton(
          onPressed: submitting ? null : onSubmit,
          child: submitting
              ? const SizedBox.square(dimension: 22, child: CircularProgressIndicator(strokeWidth: 2.5))
              : Text(l10n.submitPreferences),
        ),
      ],
    );
  }
}

/// The two pickers that could not exist until self-service had a lookup for them. Drawn only when
/// the facility actually offers a choice: a single shift is not a decision, and a picker with one
/// option in it is a control that cannot do anything.
class _OptionPickers extends ConsumerWidget {
  const _OptionPickers({required this.preferences, required this.onChanged});

  final SchedulingPreferences preferences;
  final ValueChanged<SchedulingPreferences> onChanged;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;
    final options = ref.watch(schedulingOptionsProvider).valueOrNull;
    if (options == null || options.isEmpty) return const SizedBox.shrink();

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (options.shifts.length > 1) ...[
          _SectionHeader(title: l10n.preferredShiftTitle, hint: ''),
          const SizedBox(height: Gap.sm),
          _OptionChips(
            options: options.shifts,
            selectedId: preferences.preferredShiftId,
            onSelected: (id) => onChanged(preferences.withShift(id)),
          ),
          const SizedBox(height: Gap.xl),
        ],
        if (options.departments.length > 1) ...[
          _SectionHeader(title: l10n.preferredDepartmentTitle, hint: ''),
          const SizedBox(height: Gap.sm),
          _OptionChips(
            options: options.departments,
            selectedId: preferences.preferredOrgUnitId,
            onSelected: (id) => onChanged(preferences.withDepartment(id)),
          ),
        ],
      ],
    );
  }
}

class _OptionChips extends StatelessWidget {
  const _OptionChips({
    required this.options,
    required this.selectedId,
    required this.onSelected,
  });

  final List<NamedOption> options;
  final String? selectedId;
  final ValueChanged<String?> onSelected;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return Wrap(
      spacing: 8,
      runSpacing: 8,
      children: [
        for (final option in options)
          ChoiceChip(
            label: Text(ltrIsolate(
                option.detail == null ? option.label : '${option.label} · ${option.detail}')),
            selected: option.id == selectedId,
            onSelected: (_) => onSelected(option.id),
          ),
        // Leaving it blank has to be sayable: not answering and answering "anywhere" are different
        // things to a planner, and only one of them can be typed into a chip row.
        ChoiceChip(
          label: Text(l10n.noPreference),
          selected: selectedId == null,
          onSelected: (_) => onSelected(null),
        ),
      ],
    );
  }
}

class _SectionHeader extends StatelessWidget {
  const _SectionHeader({required this.title, required this.hint});

  final String title;
  final String hint;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(title, style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700)),
        if (hint.isNotEmpty) ...[
          const SizedBox(height: Gap.xs),
          Text(hint,
              style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant)),
        ],
      ],
    );
  }
}

class _DateGrid extends StatelessWidget {
  const _DateGrid({required this.preferences, required this.onToggle});

  final SchedulingPreferences preferences;
  final ValueChanged<DateTime> onToggle;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final language = Localizations.localeOf(context).toString();
    final days = preferenceWindow(DateTime.now());
    final dayName = DateFormat.E(language);

    return GridView.count(
      crossAxisCount: 7,
      shrinkWrap: true,
      physics: const NeverScrollableScrollPhysics(),
      crossAxisSpacing: 6,
      mainAxisSpacing: 6,
      childAspectRatio: 0.82,
      children: [
        for (final day in days)
          _DayCell(
            day: day,
            label: westernDigits(day.day.toString()),
            weekdayLabel: dayName.format(day),
            selected: preferences.unavailableDates.contains(day),
            semanticLabel: '${DateFormat.MMMEd(language).format(day)} — ${l10n.unavailableLegend}',
            onTap: () => onToggle(day),
          ),
      ],
    );
  }
}

class _DayCell extends StatelessWidget {
  const _DayCell({
    required this.day,
    required this.label,
    required this.weekdayLabel,
    required this.selected,
    required this.semanticLabel,
    required this.onTap,
  });

  final DateTime day;
  final String label;
  final String weekdayLabel;
  final bool selected;
  final String semanticLabel;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Semantics(
      button: true,
      selected: selected,
      label: semanticLabel,
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(Shape.cellRadius),
        child: Container(
          decoration: BoxDecoration(
            color: selected ? unavailableFill : theme.colorScheme.surface,
            borderRadius: BorderRadius.circular(Shape.cellRadius),
            border: Border.all(color: selected ? unavailableInk : theme.colorScheme.outlineVariant),
          ),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text(
                weekdayLabel,
                style: theme.textTheme.labelSmall?.copyWith(
                  color: selected ? unavailableInk : theme.colorScheme.onSurfaceVariant,
                ),
              ),
              Text(
                label,
                style: theme.textTheme.titleMedium?.copyWith(
                  fontWeight: FontWeight.w700,
                  color: selected ? unavailableInk : theme.colorScheme.onSurface,
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _WeekdayChips extends StatelessWidget {
  const _WeekdayChips({required this.selected, required this.onToggle});

  final Set<int> selected;
  final ValueChanged<int> onToggle;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final labels = <int, String>{
      DateTime.monday: l10n.weekdayMon,
      DateTime.tuesday: l10n.weekdayTue,
      DateTime.wednesday: l10n.weekdayWed,
      DateTime.thursday: l10n.weekdayThu,
      DateTime.friday: l10n.weekdayFri,
      DateTime.saturday: l10n.weekdaySat,
      DateTime.sunday: l10n.weekdaySun,
    };

    return Wrap(
      spacing: 8,
      runSpacing: 8,
      children: [
        for (final entry in labels.entries)
          FilterChip(
            label: Text(entry.value),
            selected: selected.contains(entry.key),
            onSelected: (_) => onToggle(entry.key),
          ),
      ],
    );
  }
}
