import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../app/app_nav_bar.dart';
import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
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
    final requests = ref.watch(myOvertimeProvider);

    return Scaffold(
      appBar: AppBar(title: Text(l10n.overtimeTitle)),
      bottomNavigationBar: const AppNavBar(),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: () => _openForm(context, ref),
        icon: const Icon(Icons.add),
        label: Text(l10n.overtimeNew),
      ),
      body: requests.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, __) => _Error(error: error, onRetry: () => ref.invalidate(myOvertimeProvider)),
        data: (rows) => RefreshIndicator(
          onRefresh: () => ref.refresh(myOvertimeProvider.future),
          child: rows.isEmpty
              ? _Empty(message: l10n.overtimeNone)
              : ListView.separated(
                  padding: const EdgeInsets.fromLTRB(16, 12, 16, 96),
                  itemCount: rows.length,
                  separatorBuilder: (_, __) => const SizedBox(height: 10),
                  itemBuilder: (context, index) => _RequestCard(request: rows[index]),
                ),
        ),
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
    final (label, ink, fill) = _verdict(request, l10n);

    return Card(
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(16),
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
                Chip(
                  label: Text(label),
                  visualDensity: VisualDensity.compact,
                  backgroundColor: fill,
                  side: BorderSide(color: ink),
                  labelStyle: theme.textTheme.labelMedium?.copyWith(color: ink),
                ),
              ],
            ),
            const SizedBox(height: 4),
            Text(westernDigits(formatHours(request.hours)), style: theme.textTheme.bodyMedium),
            if (request.kind != null)
              Text(
                kindLabel(request.kind!, l10n),
                style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
              ),
            // Shown only once it differs: repeating the requested hours under themselves says
            // nothing, and the whole point of this line is that a check happened and changed it.
            if (request.validatedMinutes != null &&
                request.validatedMinutes != (request.hours * 60).round()) ...[
              const SizedBox(height: 4),
              Text(
                westernDigits(l10n.overtimeValidated(formatHours(request.validatedMinutes! / 60))),
                style: theme.textTheme.bodySmall?.copyWith(color: shiftInk),
              ),
            ],
            if (request.reason?.isNotEmpty ?? false) ...[
              const SizedBox(height: 4),
              Text(
                request.reason!,
                style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
              ),
            ],
            if (request.isRejected && (request.approvalComments?.isNotEmpty ?? false)) ...[
              const SizedBox(height: 4),
              Text(
                request.approvalComments!,
                style: theme.textTheme.bodySmall?.copyWith(color: unavailableInk),
              ),
            ],
          ],
        ),
      ),
    );
  }

  (String, Color, Color) _verdict(MyOvertimeRequest request, AppLocalizations l10n) {
    if (request.isValidated) return (l10n.overtimeStatusValidated, shiftInk, shiftFill);
    if (request.isApproved) return (l10n.overtimeStatusApproved, shiftInk, shiftFill);
    if (request.isRejected) return (l10n.overtimeStatusRejected, unavailableInk, unavailableFill);
    return (l10n.overtimeStatusPending, warningInk, warningFill);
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

    return Padding(
      padding: EdgeInsets.only(
        left: 20,
        right: 20,
        top: 20,
        bottom: MediaQuery.of(context).viewInsets.bottom + 20,
      ),
      child: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              l10n.overtimeNew,
              style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 16),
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
            const SizedBox(height: 14),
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
            const SizedBox(height: 14),
            TextField(
              controller: _hours,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              // Digits and one mark, so a keyboard that offers letters cannot put them here.
              inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9.,]'))],
              onChanged: (text) => setState(() => _draft = _draft.withHours(text)),
              decoration:
                  InputDecoration(labelText: l10n.overtimeHours, border: const OutlineInputBorder()),
            ),
            const SizedBox(height: 14),
            TextField(
              controller: _reason,
              maxLines: 3,
              maxLength: 2000,
              decoration:
                  InputDecoration(labelText: l10n.overtimeReason, border: const OutlineInputBorder()),
            ),
            if (_refusal != null) ...[
              const SizedBox(height: 4),
              Text(_refusal!, style: theme.textTheme.bodySmall?.copyWith(color: unavailableInk)),
            ],
            const SizedBox(height: 14),
            FilledButton(
              onPressed: _draft.isComplete && !_sending ? _submit : null,
              style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(50)),
              child: _sending
                  ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2))
                  : Text(l10n.overtimeSend),
            ),
          ],
        ),
      ),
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
      padding: const EdgeInsets.fromLTRB(24, 80, 24, 24),
      children: [
        Text(message, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 16),
        Center(child: OutlinedButton(onPressed: onRetry, child: Text(l10n.retry))),
      ],
    );
  }
}
