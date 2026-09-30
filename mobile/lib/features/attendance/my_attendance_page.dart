import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../app/app_nav_bar.dart';
import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import 'attendance_controller.dart';

/// The employee's own week, and the one thing they can do about it.
///
/// The team screen next door answers "who was short this week" for a manager. This answers "the
/// system thinks I never clocked out on Tuesday", which is not a report -- it is the start of a
/// correction request, and that is the only action on the screen.
class MyAttendancePage extends ConsumerWidget {
  static const path = '/my-attendance';

  const MyAttendancePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;
    final data = ref.watch(myAttendanceProvider);

    return Scaffold(
      appBar: AppBar(title: Text(l10n.myAttendanceTitle)),
      bottomNavigationBar: const AppNavBar(),
      body: data.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, __) => _Error(error: error, onRetry: () => ref.invalidate(myAttendanceProvider)),
        data: (data) => RefreshIndicator(
          onRefresh: () => ref.refresh(myAttendanceProvider.future),
          child: data.days.isEmpty
              ? _Empty(message: l10n.myAttendanceEmpty)
              : ListView.separated(
                  padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
                  itemCount: data.days.length,
                  separatorBuilder: (_, __) => const SizedBox(height: 10),
                  itemBuilder: (context, index) => _DayCard(
                    day: data.days[index],
                    correctionPending: data.hasPendingCorrection(data.days[index]),
                    onCorrect: () => _correct(context, ref, data.days[index]),
                  ),
                ),
        ),
      ),
    );
  }

  Future<void> _correct(BuildContext context, WidgetRef ref, AttendanceDay day) async {
    final l10n = AppLocalizations.of(context)!;
    final draft = await showModalBottomSheet<_CorrectionDraft>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (context) => _CorrectionSheet(day: day),
    );

    if (draft == null) return;

    String message;
    try {
      await ref.read(attendanceRepositoryProvider).submitCorrection(
            date: day.date,
            kind: draft.kind,
            checkIn: draft.checkIn,
            checkOut: draft.checkOut,
            reason: draft.reason,
          );
      message = l10n.correctionSent;
      ref.invalidate(myAttendanceProvider);
    } on DioException catch (error) {
      message = (error.response?.data is Map
              ? (error.response!.data as Map)['detail'] as String?
              : null) ??
          l10n.correctionFailed;
    }

    if (!context.mounted) return;
    ScaffoldMessenger.of(context)
      ..clearSnackBars()
      ..showSnackBar(SnackBar(content: Text(message)));
  }
}

class _DayCard extends StatelessWidget {
  const _DayCard({required this.day, required this.correctionPending, required this.onCorrect});

  final AttendanceDay day;
  final bool correctionPending;
  final VoidCallback onCorrect;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();
    final flagged = day.needsAttention;

    return Card(
      margin: EdgeInsets.zero,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: BorderSide(
          color: flagged ? warningInk : theme.colorScheme.outlineVariant,
        ),
      ),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    westernDigits(DateFormat.MMMEd(language).format(day.date)),
                    style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
                  ),
                ),
                if (correctionPending)
                  Chip(
                    label: Text(l10n.correctionPending),
                    visualDensity: VisualDensity.compact,
                    backgroundColor: warningFill,
                    side: const BorderSide(color: warningInk),
                    labelStyle: theme.textTheme.labelMedium?.copyWith(color: warningInk),
                  ),
              ],
            ),
            const SizedBox(height: 4),
            Text(punchRange(day, language, l10n), style: theme.textTheme.bodyMedium),
            Text(
              _summary(l10n),
              style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
            ),
            // Offered on every day, not only the flagged ones: the system thinking a day was fine
            // is exactly the case where only the person who worked it knows otherwise.
            if (!correctionPending) ...[
              const SizedBox(height: 8),
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: OutlinedButton(onPressed: onCorrect, child: Text(l10n.correctionAsk)),
              ),
            ],
          ],
        ),
      ),
    );
  }

  String _summary(AppLocalizations l10n) {
    if (day.isOnApprovedLeave) return l10n.attendanceOnLeave;
    if (day.isAbsent) return l10n.attendanceAbsent;
    if (day.hasMissingPunch) return l10n.attendanceMissingPunch;
    if (day.lateMinutes > 0) return l10n.attendanceLate(day.lateMinutes);
    if (day.earlyLeaveMinutes > 0) return l10n.attendanceEarly(day.earlyLeaveMinutes);
    return l10n.attendanceWorked(_hours(day.workedMinutes));
  }

  String _hours(int minutes) {
    final hours = minutes / 60;
    return westernDigits(
        hours == hours.roundToDouble() ? hours.toStringAsFixed(0) : hours.toStringAsFixed(1));
  }
}

class _CorrectionDraft {
  const _CorrectionDraft({
    required this.kind,
    required this.checkIn,
    required this.checkOut,
    required this.reason,
  });

  final CorrectionKind kind;
  final DateTime? checkIn;
  final DateTime? checkOut;
  final String reason;
}

class _CorrectionSheet extends StatefulWidget {
  const _CorrectionSheet({required this.day});

  final AttendanceDay day;

  @override
  State<_CorrectionSheet> createState() => _CorrectionSheetState();
}

class _CorrectionSheetState extends State<_CorrectionSheet> {
  late CorrectionKind _kind = CorrectionKind.forDay(widget.day);
  late DateTime? _checkIn = widget.day.checkIn?.toLocal();
  late DateTime? _checkOut = widget.day.checkOut?.toLocal();
  final _reason = TextEditingController();
  bool _missingTime = false;

  @override
  void dispose() {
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
              l10n.correctionTitle,
              style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 4),
            Text(
              westernDigits(DateFormat.MMMEd(language).format(widget.day.date)),
              style: theme.textTheme.bodyMedium?.copyWith(color: theme.colorScheme.onSurfaceVariant),
            ),
            const SizedBox(height: 14),
            Text(l10n.correctionKind, style: theme.textTheme.labelLarge),
            const SizedBox(height: 6),
            RadioGroup<CorrectionKind>(
              groupValue: _kind,
              onChanged: (value) => setState(() => _kind = value!),
              child: Column(
                children: [
                  for (final kind in CorrectionKind.values)
                    RadioListTile<CorrectionKind>(
                      contentPadding: EdgeInsets.zero,
                      dense: true,
                      value: kind,
                      title: Text(_kindLabel(kind, l10n)),
                    ),
                ],
              ),
            ),
            const SizedBox(height: 6),
            _TimeField(
              label: l10n.correctionCheckIn,
              value: _checkIn,
              startFrom: _checkOut,
              date: widget.day.date,
              language: language,
              onPick: (picked) => setState(() {
                _checkIn = picked;
                _missingTime = false;
              }),
            ),
            const SizedBox(height: 10),
            _TimeField(
              label: l10n.correctionCheckOut,
              value: _checkOut,
              startFrom: _checkIn,
              date: widget.day.date,
              language: language,
              onPick: (picked) => setState(() {
                _checkOut = picked;
                _missingTime = false;
              }),
            ),
            if (_missingTime) ...[
              const SizedBox(height: 6),
              Text(
                l10n.correctionNeedsTime,
                style: theme.textTheme.bodySmall?.copyWith(color: unavailableInk),
              ),
            ],
            const SizedBox(height: 14),
            TextField(
              controller: _reason,
              maxLines: 3,
              maxLength: 2000,
              onChanged: (_) => setState(() {}),
              decoration:
                  InputDecoration(labelText: l10n.correctionReason, border: const OutlineInputBorder()),
            ),
            const SizedBox(height: 4),
            FilledButton(
              // The reason is what the manager reads to decide, and the API refuses an empty one.
              onPressed: _reason.text.trim().isEmpty ? null : _send,
              style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(50)),
              child: Text(l10n.correctionSend),
            ),
          ],
        ),
      ),
    );
  }

  void _send() {
    if (_checkIn == null && _checkOut == null) {
      setState(() => _missingTime = true);
      return;
    }

    Navigator.of(context).pop(_CorrectionDraft(
      kind: _kind,
      checkIn: _checkIn,
      checkOut: endOfShift(_checkIn, _checkOut),
      reason: _reason.text.trim(),
    ));
  }

  String _kindLabel(CorrectionKind kind, AppLocalizations l10n) => switch (kind) {
        CorrectionKind.missingPunch => l10n.correctionMissingPunch,
        CorrectionKind.timeCorrection => l10n.correctionTimeWrong,
        CorrectionKind.wholeDay => l10n.correctionWholeDay,
      };
}

/// A check-out earlier on the clock than the check-in belongs to the next morning, because the
/// shift crossed midnight. Returning it on the day it was picked would send the server a shift
/// that ended before it started.
///
/// Only applied when both times are known: one time on its own says nothing about which day the
/// other one fell on.
DateTime? endOfShift(DateTime? checkIn, DateTime? checkOut) {
  if (checkIn == null || checkOut == null) return checkOut;
  return checkOut.isAfter(checkIn) ? checkOut : checkOut.add(const Duration(days: 1));
}

/// A time on the day being corrected. The picker asks only for the clock time: the date is not the
/// employee's to choose, because the request is about one day and that day is the card they
/// opened. Taking it from [date] rather than from "now" is the whole point -- a day with no
/// recorded punch to start from would otherwise be corrected onto today.
class _TimeField extends StatelessWidget {
  const _TimeField({
    required this.label,
    required this.value,
    required this.startFrom,
    required this.date,
    required this.language,
    required this.onPick,
  });

  final String label;
  final DateTime? value;

  /// Where the dial opens when this field has nothing on it yet: the other end of the same shift.
  /// Midnight is never the answer anyone is looking for, and the counterpart is one turn away
  /// from it.
  final DateTime? startFrom;

  final DateTime date;
  final String language;
  final ValueChanged<DateTime> onPick;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final shown = value == null
        ? l10n.correctionUnset
        : ltrIsolate(westernDigits(DateFormat.Hm(language).format(value!)));

    return OutlinedButton.icon(
      onPressed: () => _pick(context),
      icon: const Icon(Icons.schedule_outlined),
      label: Text('$label · $shown'),
      style: OutlinedButton.styleFrom(minimumSize: const Size.fromHeight(50)),
    );
  }

  Future<void> _pick(BuildContext context) async {
    final base = value ?? startFrom ?? date;
    final picked = await showTimePicker(
      context: context,
      initialTime: TimeOfDay(hour: base.hour, minute: base.minute),
    );

    if (picked == null) return;

    // A recorded time keeps its own date -- a night shift's check-out is already on the following
    // morning -- and one being set from nothing starts on the day the request is about.
    final on = value ?? date;
    onPick(DateTime(on.year, on.month, on.day, picked.hour, picked.minute));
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
