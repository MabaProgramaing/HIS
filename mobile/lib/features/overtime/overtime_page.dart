import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../../app/ui.dart';
import '../home/ess_models.dart';
import 'overtime_controller.dart';

/// Claiming the hours that were worked past the shift.
///
/// The approvals queue next door has had an overtime tab since it was built and nothing could put
/// anything in it from a phone: the manager could decide overtime requests, and the person who
/// worked the hours could not raise one.
class OvertimePage extends ConsumerWidget {
  static const path = '/overtime';

  const OvertimePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;

    return AsyncScreen<List<MyOvertimeRequest>>(
      title: l10n.overtimeTitle,
      provider: myOvertimeProvider,
      emptyWhen: (rows) => rows.isEmpty,
      emptyMessage: l10n.overtimeNone,
      floatingActionButton: FloatingActionButton.extended(
        onPressed: () => _openForm(context, ref),
        icon: const Icon(Icons.add),
        label: Text(l10n.overtimeNew),
      ),
      builder: (context, rows) => CardList(
        itemCount: rows.length,
        itemBuilder: (context, index) => _RequestCard(request: rows[index]),
      ),
    );
  }

  Future<void> _openForm(BuildContext context, WidgetRef ref) async {
    final sent = await showModalBottomSheet<bool>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (context) => const _RequestForm(),
    );

    if (sent == true) ref.invalidate(myOvertimeProvider);
  }
}

class _RequestCard extends StatelessWidget {
  const _RequestCard({required this.request});

  final MyOvertimeRequest request;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();
    final (label, tone) = _verdict(request, l10n);

    return AppCard(
      child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    westernDigits(DateFormat.MMMEd(language).format(request.date)),
                    style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
                  ),
                ),
                StatusChip(label: label, tone: tone),
              ],
            ),
            const SizedBox(height: Gap.xs),
            Text(hoursLabel(request.hours, l10n), style: theme.textTheme.bodyMedium),
            if (request.kind != null)
              Text(
                kindLabel(request.kind!, l10n),
                style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
              ),
            // Shown only once it differs: repeating the requested hours under themselves says
            // nothing, and the whole point of this line is that a check happened and changed it.
            if (request.validatedMinutes != null &&
                request.validatedMinutes != (request.hours * 60).round()) ...[
              const SizedBox(height: Gap.xs),
              Text(
                l10n.overtimeValidated(hoursLabel(request.validatedMinutes! / 60, l10n)),
                style: theme.textTheme.bodySmall?.copyWith(color: shiftInk),
              ),
            ],
            if (request.reason?.isNotEmpty ?? false) ...[
              const SizedBox(height: Gap.xs),
              Text(
                request.reason!,
                style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
              ),
            ],
            if (request.isRejected && (request.approvalComments?.isNotEmpty ?? false)) ...[
              const SizedBox(height: Gap.xs),
              Text(
                request.approvalComments!,
                style: theme.textTheme.bodySmall?.copyWith(color: unavailableInk),
              ),
            ],
          ],
        ),
    );
  }

  (String, StatusTone) _verdict(MyOvertimeRequest request, AppLocalizations l10n) {
    if (request.isValidated) return (l10n.overtimeStatusValidated, StatusTone.positive);
    if (request.isApproved) return (l10n.overtimeStatusApproved, StatusTone.positive);
    if (request.isRejected) return (l10n.overtimeStatusRejected, StatusTone.blocked);
    return (l10n.overtimeStatusPending, StatusTone.warning);
  }
}

String kindLabel(OvertimeKind kind, AppLocalizations l10n) => switch (kind) {
      OvertimeKind.planned => l10n.overtimeKindPlanned,
      OvertimeKind.unplanned => l10n.overtimeKindUnplanned,
      OvertimeKind.emergency => l10n.overtimeKindEmergency,
      OvertimeKind.roster => l10n.overtimeKindRoster,
      OvertimeKind.holiday => l10n.overtimeKindHoliday,
      OvertimeKind.night => l10n.overtimeKindNight,
    };

/// "2" rather than "2.0", "2.5" rather than "2.50". A trailing zero on a whole number of hours
/// reads like a defect, and the second decimal is never anything but zero.
String formatHours(double hours) =>
    hours == hours.roundToDouble() ? hours.toStringAsFixed(0) : hours.toStringAsFixed(1);

/// The number with its unit on it. A bare "2" under a date says nothing about what two of, and
/// this card is the one place the hours are the whole content. The count is passed alongside the
/// text because Arabic needs it to choose between "ساعتان" and "2.5 ساعة" -- a formatted string
/// cannot be counted.
String hoursLabel(double hours, AppLocalizations l10n) =>
    westernDigits(l10n.overtimeHoursCount(hours, formatHours(hours)));

class _RequestForm extends ConsumerStatefulWidget {
  const _RequestForm();

  @override
  ConsumerState<_RequestForm> createState() => _RequestFormState();
}

class _RequestFormState extends ConsumerState<_RequestForm> {
  OvertimeDraft _draft = const OvertimeDraft();
  final _hours = TextEditingController();
  final _reason = TextEditingController();
  bool _sending = false;
  String? _refusal;

  @override
  void dispose() {
    _hours.dispose();
    _reason.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();

    return FormSheet(
      title: l10n.overtimeNew,
      children: [
            const SizedBox(height: Gap.lg),
            DropdownButtonFormField<OvertimeKind>(
              initialValue: _draft.kind,
              decoration:
                  InputDecoration(labelText: l10n.overtimeKind, border: const OutlineInputBorder()),
              items: [
                for (final kind in OvertimeKind.values)
                  DropdownMenuItem(value: kind, child: Text(kindLabel(kind, l10n))),
              ],
              onChanged: (kind) => setState(() => _draft = _draft.withKind(kind)),
            ),
            const SizedBox(height: Gap.lg),
            OutlinedButton.icon(
              onPressed: _pickDate,
              icon: const Icon(Icons.today_outlined),
              label: Text(
                _draft.date == null
                    ? l10n.overtimePickDate
                    : westernDigits(DateFormat.MMMEd(language).format(_draft.date!)),
              ),
              style: OutlinedButton.styleFrom(minimumSize: const Size.fromHeight(52)),
            ),
            const SizedBox(height: Gap.lg),
            TextField(
              controller: _hours,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              // Digits and one mark, so a keyboard that offers letters cannot put them here.
              inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9.,]'))],
              onChanged: (text) => setState(() => _draft = _draft.withHours(text)),
              decoration:
                  InputDecoration(labelText: l10n.overtimeHours, border: const OutlineInputBorder()),
            ),
            const SizedBox(height: Gap.lg),
            TextField(
              controller: _reason,
              maxLines: 3,
              maxLength: 2000,
              decoration:
                  InputDecoration(labelText: l10n.overtimeReason, border: const OutlineInputBorder()),
            ),
            if (_refusal != null) ...[
              const SizedBox(height: Gap.xs),
              Text(_refusal!, style: theme.textTheme.bodySmall?.copyWith(color: unavailableInk)),
            ],
            const SizedBox(height: Gap.lg),
            FilledButton(
              onPressed: _draft.isComplete && !_sending ? _submit : null,
              style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(50)),
              child: _sending
                  ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2))
                  : Text(l10n.overtimeSend),
            ),
         
      ],
    );
  }

  /// A month either side. Overtime is usually claimed for a day already worked, and planned
  /// overtime is asked for shortly before -- a year of either direction is a scrolling exercise.
  Future<void> _pickDate() async {
    final now = DateTime.now();
    final today = DateTime(now.year, now.month, now.day);

    final picked = await showDatePicker(
      context: context,
      initialDate: _draft.date ?? today,
      firstDate: today.subtract(const Duration(days: 30)),
      lastDate: today.add(const Duration(days: 30)),
    );

    if (picked == null) return;
    setState(() => _draft = _draft.withDate(DateTime(picked.year, picked.month, picked.day)));
  }

  Future<void> _submit() async {
    final l10n = AppLocalizations.of(context)!;
    setState(() {
      _sending = true;
      _refusal = null;
    });

    try {
      await ref.read(overtimeRepositoryProvider).submit(_draft.withReason(_reason.text));
      if (!mounted) return;
      Navigator.of(context).pop(true);
      ScaffoldMessenger.of(context)
        ..clearSnackBars()
        ..showSnackBar(SnackBar(content: Text(l10n.overtimeSent)));
    } on DioException catch (error) {
      if (!mounted) return;
      setState(() {
        _sending = false;
        _refusal = overtimeRefusal(error, l10n) ?? l10n.overtimeFailed;
      });
    }
  }
}


