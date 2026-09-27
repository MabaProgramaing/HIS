import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../app/app_nav_bar.dart';
import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import 'attendance_controller.dart';

/// The team's last seven days, as the recalculation worked them out.
///
/// Corrections to any of this are already a queue on the approvals screen; this is the other half
/// of that conversation -- what actually got recorded, so a manager deciding on a correction can
/// see the day it is about.
class AttendancePage extends ConsumerStatefulWidget {
  static const path = '/attendance';

  const AttendancePage({super.key});

  @override
  ConsumerState<AttendancePage> createState() => _AttendancePageState();
}

class _AttendancePageState extends ConsumerState<AttendancePage> {
  bool _exceptionsOnly = false;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final query = (exceptionsOnly: _exceptionsOnly);
    final days = ref.watch(teamAttendanceProvider(query));

    return Scaffold(
      appBar: AppBar(title: Text(l10n.attendanceTitle)),
      bottomNavigationBar: const AppNavBar(),
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(teamAttendanceProvider(query).future),
        child: days.when(
          loading: () => const Center(child: CircularProgressIndicator()),
          error: (error, __) => _Error(
            error: error,
            onRetry: () => ref.invalidate(teamAttendanceProvider(query)),
          ),
          data: (rows) => ListView(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
            children: [
              Text(
                l10n.attendanceWindow(attendanceWindowDays),
                style: Theme.of(context).textTheme.bodySmall?.copyWith(
                      color: Theme.of(context).colorScheme.onSurfaceVariant,
                    ),
              ),
              const SizedBox(height: 10),
              // The filter the API offers, rather than one done here: "exceptions" is the server's
              // own definition, and re-deciding it on the phone would mean two answers to the same
              // question.
              SwitchListTile(
                contentPadding: EdgeInsets.zero,
                value: _exceptionsOnly,
                onChanged: (value) => setState(() => _exceptionsOnly = value),
                title: Text(l10n.attendanceExceptionsOnly),
              ),
              const SizedBox(height: 4),
              if (rows.isEmpty)
                Padding(
                  padding: const EdgeInsets.only(top: 48),
                  child: Text(
                    _exceptionsOnly ? l10n.attendanceNoExceptions : l10n.attendanceNone,
                    textAlign: TextAlign.center,
                    style: Theme.of(context).textTheme.bodyLarge,
                  ),
                ),
              for (final day in rows) ...[
                _DayCard(day: day),
                const SizedBox(height: 10),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

class _DayCard extends StatelessWidget {
  const _DayCard({required this.day});

  final AttendanceDay day;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();
    final flagged = day.needsAttention;

    return Card(
      margin: EdgeInsets.zero,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(14),
        side: BorderSide(color: flagged ? warningInk : theme.colorScheme.outlineVariant),
      ),
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    ltrIsolate(day.employeeName),
                    style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
                  ),
                ),
                Text(
                  westernDigits(DateFormat.MMMEd(language).format(day.date)),
                  style: theme.textTheme.labelMedium
                      ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
                ),
              ],
            ),
            const SizedBox(height: 6),
            Text(_punches(context, language), style: theme.textTheme.bodyMedium),
            const SizedBox(height: 8),
            Wrap(
              spacing: 6,
              runSpacing: 6,
              children: [
                _Tag(
                  label: l10n.attendanceWorked(_hours(day.workedMinutes)),
                  tone: _Tone.neutral,
                ),
                if (day.requiredMinutes > 0)
                  _Tag(
                    label: l10n.attendanceRequired(_hours(day.requiredMinutes)),
                    tone: _Tone.neutral,
                  ),
                if (day.lateMinutes > 0)
                  _Tag(label: l10n.attendanceLate(day.lateMinutes), tone: _Tone.warning),
                if (day.earlyLeaveMinutes > 0)
                  _Tag(label: l10n.attendanceEarly(day.earlyLeaveMinutes), tone: _Tone.warning),
                if (day.overtimeMinutes > 0)
                  _Tag(label: l10n.attendanceOvertime(_hours(day.overtimeMinutes)), tone: _Tone.neutral),
                if (day.hasMissingPunch)
                  _Tag(label: l10n.attendanceMissingPunch, tone: _Tone.blocking),
                if (day.isAbsent) _Tag(label: l10n.attendanceAbsent, tone: _Tone.blocking),
                if (day.isOnApprovedLeave)
                  _Tag(label: l10n.attendanceOnLeave, tone: _Tone.neutral),
              ],
            ),
          ],
        ),
      ),
    );
  }

  String _punches(BuildContext context, String language) {
    final l10n = AppLocalizations.of(context)!;
    final format = DateFormat.Hm(language);
    final inAt = day.checkIn, outAt = day.checkOut;

    final range = inAt == null && outAt == null
        ? l10n.attendanceNoPunches
        : ltrIsolate(
            '${inAt == null ? '—' : westernDigits(format.format(inAt.toLocal()))}'
            ' — '
            '${outAt == null ? '—' : westernDigits(format.format(outAt.toLocal()))}');

    final shift = day.shiftName;
    return shift == null || shift.isEmpty ? range : '$range · ${ltrIsolate(shift)}';
  }

  /// "11.2" rather than "671 minutes": a manager reads a day in hours.
  String _hours(int minutes) {
    final hours = minutes / 60;
    return westernDigits(
        hours == hours.roundToDouble() ? hours.toStringAsFixed(0) : hours.toStringAsFixed(1));
  }
}

enum _Tone { neutral, warning, blocking }

class _Tag extends StatelessWidget {
  const _Tag({required this.label, required this.tone});

  final String label;
  final _Tone tone;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final (fill, ink) = switch (tone) {
      _Tone.neutral => (theme.colorScheme.surfaceContainerHighest, theme.colorScheme.onSurface),
      _Tone.warning => (warningFill, warningInk),
      _Tone.blocking => (unavailableFill, unavailableInk),
    };

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
      decoration: BoxDecoration(color: fill, borderRadius: BorderRadius.circular(9)),
      child: Text(label, style: theme.textTheme.labelMedium?.copyWith(color: ink)),
    );
  }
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
