import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import 'service_breaks_controller.dart';

/// Spec §187. Four endpoints' worth of decision with a direct effect on what an employee is owed,
/// and nothing anywhere that made it.
///
/// The riskiest screen in the app, and it is built to behave like it: the summary spells out what
/// the toggles will exclude before anything is sent, recording asks for confirmation, and the
/// three flags that no calculator reads yet are labelled as recorded rather than applied. A break
/// cannot be deleted once written -- only closed -- so the confirmation is not ceremony.
class ServiceBreaksPage extends ConsumerStatefulWidget {
  static const path = '/service-breaks';

  const ServiceBreaksPage({super.key});

  @override
  ConsumerState<ServiceBreaksPage> createState() => _ServiceBreaksPageState();
}

class _ServiceBreaksPageState extends ConsumerState<ServiceBreaksPage> {
  TeamMember? _employee;
  DateTime? _start;
  DateTime? _end;
  final _reason = TextEditingController();
  Set<BreakEffect> _effects = {};
  bool _saving = false;

  @override
  void dispose() {
    _reason.dispose();
    super.dispose();
  }

  /// Takes the employee the screen is actually showing, not only one the user re-picked. The
  /// dropdown defaults to the first of the team, so requiring an explicit selection left the
  /// button dead on a form that looked complete.
  bool _completeFor(TeamMember? employee) =>
      employee != null && _start != null && _end != null && _reason.text.trim().isNotEmpty;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final team = ref.watch(teamProvider);

    return Scaffold(
      appBar: AppBar(title: Text(l10n.breakTitle)),
      body: team.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, __) => _Error(error: error, onRetry: () => ref.invalidate(teamProvider)),
        data: (members) {
          if (members.isEmpty) return _Empty(message: l10n.breakNoTeam);
          final employee = _employee ?? members.first;

          return ListView(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
            children: [
              _EmployeePicker(
                members: members,
                selected: employee,
                onSelected: (member) => setState(() => _employee = member),
              ),
              const SizedBox(height: 16),
              _ExistingBreaks(employeeId: employee.id),
              const Divider(height: 32),
              Text(l10n.breakRecordHeading,
                  style: Theme.of(context).textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700)),
              const SizedBox(height: 12),
              _DateRow(
                start: _start,
                end: _end,
                onStart: (date) => setState(() => _start = date),
                onEnd: (date) => setState(() => _end = date),
              ),
              const SizedBox(height: 12),
              TextField(
                controller: _reason,
                decoration: InputDecoration(labelText: l10n.breakReason),
                onChanged: (_) => setState(() {}),
              ),
              const SizedBox(height: 20),
              _Presets(current: _effects, onPicked: (set) => setState(() => _effects = {...set})),
              const SizedBox(height: 12),
              _EffectToggles(
                selected: _effects,
                onToggled: (effect) => setState(() {
                  _effects = {..._effects};
                  if (!_effects.remove(effect)) _effects.add(effect);
                }),
              ),
              const SizedBox(height: 16),
              _Summary(days: _days, effects: _effects),
              const SizedBox(height: 20),
              FilledButton(
                onPressed:
                    _completeFor(employee) && !_saving ? () => _confirmAndRecord(employee) : null,
                child: _saving
                    ? const SizedBox.square(dimension: 22, child: CircularProgressIndicator(strokeWidth: 2.5))
                    : Text(l10n.breakRecord),
              ),
            ],
          );
        },
      ),
    );
  }

  int? get _days =>
      _start == null || _end == null ? null : _end!.difference(_start!).inDays + 1;

  Future<void> _confirmAndRecord(TeamMember employee) async {
    final l10n = AppLocalizations.of(context)!;

    // A recorded break cannot be removed, only closed, and one of these flags is already wired
    // into what a leaver is paid. Asking once is cheaper than the alternative.
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(l10n.breakConfirmTitle),
        content: Text(l10n.breakConfirmBody(employee.name, _days ?? 0)),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: Text(l10n.cancel)),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: Text(l10n.breakRecord)),
        ],
      ),
    );
    if (confirmed != true) return;

    setState(() => _saving = true);
    String message;
    try {
      await ref.read(serviceBreaksRepositoryProvider).record(
            employeeId: employee.id,
            start: _start!,
            end: _end!,
            reason: _reason.text.trim(),
            effects: _effects,
          );
      ref.invalidate(employeeBreaksProvider(employee.id));
      message = l10n.breakRecorded;
      _start = null;
      _end = null;
      _reason.clear();
      _effects = {};
    } on DioException catch (error) {
      final status = error.response?.statusCode;
      message = status != null ? l10n.loadFailedServer(status) : l10n.loadFailedOffline;
    } catch (_) {
      message = l10n.breakFailed;
    }

    if (!mounted) return;
    setState(() => _saving = false);
    ScaffoldMessenger.of(context)
      ..clearSnackBars()
      ..showSnackBar(SnackBar(content: Text(message)));
  }
}

class _EmployeePicker extends StatelessWidget {
  const _EmployeePicker({required this.members, required this.selected, required this.onSelected});

  final List<TeamMember> members;
  final TeamMember selected;
  final ValueChanged<TeamMember> onSelected;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return DropdownButtonFormField<String>(
      initialValue: selected.id,
      decoration: InputDecoration(labelText: l10n.breakEmployee),
      items: [
        for (final member in members)
          DropdownMenuItem(
            value: member.id,
            child: Text(ltrIsolate('${member.name} · ${member.employeeNumber}')),
          ),
      ],
      onChanged: (id) {
        final match = members.where((m) => m.id == id).firstOrNull;
        if (match != null) onSelected(match);
      },
    );
  }
}

class _ExistingBreaks extends ConsumerWidget {
  const _ExistingBreaks({required this.employeeId});

  final String employeeId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();
    final breaks = ref.watch(employeeBreaksProvider(employeeId));

    return breaks.when(
      loading: () => const LinearProgressIndicator(),
      error: (_, __) => Text(l10n.loadFailed, style: theme.textTheme.bodySmall),
      data: (rows) {
        if (rows.isEmpty) {
          return Text(l10n.breakNone,
              style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant));
        }
        final format = DateFormat.yMMMd(language);
        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(l10n.breakExisting, style: theme.textTheme.titleSmall),
            const SizedBox(height: 6),
            for (final row in rows)
              Padding(
                padding: const EdgeInsets.only(bottom: 4),
                child: Text(
                  '${westernDigits(format.format(row.start))}'
                  '${row.end == null ? '' : ' — ${westernDigits(format.format(row.end!))}'}'
                  ' · ${row.reason}',
                  style: theme.textTheme.bodySmall,
                ),
              ),
          ],
        );
      },
    );
  }
}

class _DateRow extends StatelessWidget {
  const _DateRow({
    required this.start,
    required this.end,
    required this.onStart,
    required this.onEnd,
  });

  final DateTime? start;
  final DateTime? end;
  final ValueChanged<DateTime> onStart;
  final ValueChanged<DateTime> onEnd;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return Row(
      children: [
        Expanded(child: _DateField(label: l10n.breakFrom, value: start, onPicked: onStart)),
        const SizedBox(width: 10),
        Expanded(child: _DateField(label: l10n.breakTo, value: end, onPicked: onEnd)),
      ],
    );
  }
}

class _DateField extends StatelessWidget {
  const _DateField({required this.label, required this.value, required this.onPicked});

  final String label;
  final DateTime? value;
  final ValueChanged<DateTime> onPicked;

  @override
  Widget build(BuildContext context) {
    final language = Localizations.localeOf(context).toString();
    final format = DateFormat.yMMMd(language);

    return InkWell(
      onTap: () async {
        final now = DateTime.now();
        final picked = await showDatePicker(
          context: context,
          initialDate: value ?? now,
          firstDate: DateTime(now.year - 10),
          lastDate: DateTime(now.year + 5),
        );
        if (picked != null) onPicked(picked);
      },
      child: InputDecorator(
        decoration: InputDecoration(labelText: label),
        child: Text(value == null ? '—' : westernDigits(format.format(value!))),
      ),
    );
  }
}

class _Presets extends StatelessWidget {
  const _Presets({required this.current, required this.onPicked});

  final Set<BreakEffect> current;
  final ValueChanged<Set<BreakEffect>> onPicked;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final labels = {
      'rehire': l10n.breakPresetRehire,
      'unpaidLeave': l10n.breakPresetUnpaidLeave,
      'secondment': l10n.breakPresetSecondment,
    };

    return Wrap(
      spacing: 8,
      runSpacing: 8,
      children: [
        for (final entry in labels.entries)
          ChoiceChip(
            label: Text(entry.value),
            selected: _setEquals(breakPresets[entry.key]!, current),
            onSelected: (_) => onPicked(breakPresets[entry.key]!),
          ),
      ],
    );
  }

  bool _setEquals(Set<BreakEffect> a, Set<BreakEffect> b) =>
      a.length == b.length && a.every(b.contains);
}

class _EffectToggles extends StatelessWidget {
  const _EffectToggles({required this.selected, required this.onToggled});

  final Set<BreakEffect> selected;
  final ValueChanged<BreakEffect> onToggled;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final labels = {
      BreakEffect.seniority: l10n.breakSeniority,
      BreakEffect.leave: l10n.breakLeave,
      BreakEffect.benefits: l10n.breakBenefits,
      BreakEffect.endOfService: l10n.breakEndOfService,
    };

    return Column(
      children: [
        for (final entry in labels.entries)
          SwitchListTile(
            contentPadding: EdgeInsets.zero,
            value: selected.contains(entry.key),
            onChanged: (_) => onToggled(entry.key),
            title: Text(entry.value),
            subtitle: Text(
              effectsThatBite.contains(entry.key) ? l10n.breakEffectLive : l10n.breakEffectRecorded,
              style: theme.textTheme.bodySmall?.copyWith(
                color: effectsThatBite.contains(entry.key)
                    ? warningInk
                    : theme.colorScheme.onSurfaceVariant,
              ),
            ),
          ),
      ],
    );
  }
}

class _Summary extends StatelessWidget {
  const _Summary({required this.days, required this.effects});

  final int? days;
  final Set<BreakEffect> effects;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final labels = {
      BreakEffect.seniority: l10n.breakSeniority,
      BreakEffect.leave: l10n.breakLeave,
      BreakEffect.benefits: l10n.breakBenefits,
      BreakEffect.endOfService: l10n.breakEndOfService,
    };
    final cut = effects.map((e) => labels[e]!).join('، ');
    final nothing = effects.isEmpty;

    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: nothing ? shiftFill : warningFill,
        borderRadius: BorderRadius.circular(14),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            nothing
                ? l10n.breakCutsNothing
                : l10n.breakCuts(westernDigits('${days ?? 0}'), cut),
            style: theme.textTheme.titleSmall?.copyWith(
              fontWeight: FontWeight.w700,
              color: nothing ? shiftInk : warningInk,
            ),
          ),
          const SizedBox(height: 4),
          Text(
            nothing ? l10n.breakCutsNothingBody : l10n.breakCutsBody,
            style: theme.textTheme.bodySmall?.copyWith(color: nothing ? shiftInk : warningInk),
          ),
        ],
      ),
    );
  }
}

class _Empty extends StatelessWidget {
  const _Empty({required this.message});

  final String message;

  @override
  Widget build(BuildContext context) => ListView(
        padding: const EdgeInsets.fromLTRB(24, 80, 24, 24),
        children: [
          Text(message, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium)
        ],
      );
}

class _Error extends StatelessWidget {
  const _Error({required this.error, required this.onRetry});

  final Object error;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final status = error is DioException ? (error as DioException).response?.statusCode : null;
    final message = status != null
        ? l10n.loadFailedServer(status)
        : (error is DioException ? l10n.loadFailedOffline : l10n.loadFailed);

    return ListView(
      padding: const EdgeInsets.fromLTRB(24, 48, 24, 24),
      children: [
        Text(message, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 16),
        Center(child: OutlinedButton(onPressed: onRetry, child: Text(l10n.retry))),
      ],
    );
  }
}
