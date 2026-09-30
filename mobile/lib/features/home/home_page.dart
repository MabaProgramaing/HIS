import '../../app/app_nav_bar.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../../core/auth/auth_controller.dart';
import '../../core/config/locale_controller.dart';
import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../leave/leave_page.dart';
import '../attendance/my_attendance_page.dart';
import '../open_shifts/open_shifts_page.dart';
import '../overtime/overtime_page.dart';
import 'ess_models.dart';
import 'home_controller.dart';

/// The four things worth opening a phone for: the next shift, the balance, a credential about to
/// lapse, and the payslip. Everything the web app carries that is settings, policy or reporting
/// stays on the web app.
class HomePage extends ConsumerWidget {
  static const path = '/';

  const HomePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;
    final home = ref.watch(essHomeProvider);

    return Scaffold(
      appBar: AppBar(
        title: Text(l10n.appTitle),
        actions: [
          TextButton(
            onPressed: () => ref.read(localeControllerProvider.notifier).toggle(),
            child: Text(l10n.languageToggle),
          ),
          IconButton(
            tooltip: l10n.signOut,
            icon: const Icon(Icons.logout),
            onPressed: () => ref.read(authControllerProvider.notifier).signOut(),
          ),
        ],
      ),
      bottomNavigationBar: const AppNavBar(),
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(essHomeProvider.future),
        child: home.when(
          loading: () => const Center(child: CircularProgressIndicator()),
          error: (error, __) => _ErrorState(
            error: error,
            onRetry: () => ref.invalidate(essHomeProvider),
          ),
          data: (data) => _HomeBody(data: data),
        ),
      ),
    );
  }
}

class _ErrorState extends StatelessWidget {
  const _ErrorState({required this.error, required this.onRetry});

  final Object error;
  final VoidCallback onRetry;

  /// "Something went wrong" tells the reader nothing they can act on. Whether the request never
  /// left the phone or the server refused it decides whether to check the signal or call someone,
  /// so the two say different things.
  String _message(AppLocalizations l10n) {
    final status = error is DioException ? (error as DioException).response?.statusCode : null;
    if (status != null) return l10n.loadFailedServer(status);
    return error is DioException ? l10n.loadFailedOffline : l10n.loadFailed;
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    // Scrollable so the pull-to-refresh above it still works when the body is this short.
    return ListView(
      padding: const EdgeInsets.fromLTRB(24, 80, 24, 24),
      children: [
        Text(_message(l10n), textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 16),
        Center(child: OutlinedButton(onPressed: onRetry, child: Text(l10n.retry))),
      ],
    );
  }
}

class _HomeBody extends StatelessWidget {
  const _HomeBody({required this.data});

  final EssHome data;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).languageCode;
    final now = DateTime.now();

    return ListView(
      padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
      children: [
        Text(
          isMorning(now) ? l10n.greetingMorning : l10n.greetingEvening,
          style: theme.textTheme.bodyMedium?.copyWith(color: theme.colorScheme.onSurfaceVariant),
        ),
        Text(
          data.profile.displayName(language),
          style: theme.textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w700),
        ),
        const SizedBox(height: 20),
        _NextShiftCard(shift: data.nextShift),
        const SizedBox(height: 12),
        _LeaveBalanceCard(balance: data.leave),
        if (data.expiringCredential != null) ...[
          const SizedBox(height: 12),
          _CredentialWarning(credential: data.expiringCredential!, now: now),
        ],
        // Only when there is something on the noticeboard. A row that says "none" every day is a
        // row that stops being read on the day it says three.
        if (data.openShiftCount > 0) ...[
          const SizedBox(height: 12),
          _OpenShiftsTile(count: data.openShiftCount),
        ],
        const SizedBox(height: 12),
        // Not a repeat of the navigation bar's "attendance": that one is the manager's view of
        // their team, and this is the employee's own week -- the only place they can say the
        // system got a day wrong. A manager needs both, and neither answers the other.
        _MyAttendanceTile(),
        const SizedBox(height: 12),
        // Beside attendance rather than anywhere else: both are about the hours this person
        // worked, and the day you want to claim for is the day you just looked at.
        _OvertimeTile(),
        const SizedBox(height: 12),
        if (!data.managesATeam) _PreferencesTile(submitted: data.preferencesOnFile),
        // What is in the navigation bar is not repeated here -- nothing should have two doors on
        // one screen. These two are the ones the bar has no room for: Material stops at five
        // destinations, and of the manager's six screens these are the two opened least often.
        // Service breaks would have kept its tile regardless: it is the one screen that writes
        // something irreversible, and it is worth opening on purpose rather than by mis-tap.
        if (data.managesATeam) ...[
          const SizedBox(height: 12),
          _ManagerTile(
            icon: Icons.badge_outlined,
            label: AppLocalizations.of(context)!.openEmployee,
            route: '/employee',
          ),
          const SizedBox(height: 12),
          _ManagerTile(
            icon: Icons.swap_horiz_outlined,
            label: AppLocalizations.of(context)!.openPool,
            route: '/staffing-pool',
          ),
          const SizedBox(height: 12),
          _ManagerTile(
            icon: Icons.event_busy_outlined,
            label: AppLocalizations.of(context)!.openBreaks,
            route: '/service-breaks',
          ),
        ],
        const SizedBox(height: 12),
        _PayslipTile(count: data.payslipCount),
      ],
    );
  }
}

class _NextShiftCard extends StatelessWidget {
  const _NextShiftCard({required this.shift});

  final NextShift? shift;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    return Card(
      margin: EdgeInsets.zero,
      color: shiftFill,
      child: Padding(
        padding: const EdgeInsets.all(18),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              l10n.nextShift,
              style: theme.textTheme.labelLarge?.copyWith(color: shiftInk),
            ),
            const SizedBox(height: 8),
            if (shift == null)
              Text(
                l10n.noUpcomingShift,
                style: theme.textTheme.bodyMedium?.copyWith(color: shiftInk),
              )
            else ...[
              Text(
                _headline(context, shift!.entry),
                style: theme.textTheme.headlineSmall?.copyWith(
                  fontWeight: FontWeight.w700,
                  color: shiftInk,
                ),
              ),
              const SizedBox(height: 4),
              Text(
                _subtitle(context, shift!),
                style: theme.textTheme.bodyMedium?.copyWith(color: shiftInk),
              ),
            ],
          ],
        ),
      ),
    );
  }

  String _headline(BuildContext context, RosterEntry entry) {
    final l10n = AppLocalizations.of(context)!;
    final language = Localizations.localeOf(context).toString();
    final now = DateTime.now();
    final days = entry.date.difference(DateTime(now.year, now.month, now.day)).inDays;

    final day = switch (days) {
      0 => l10n.dayToday,
      1 => l10n.dayTomorrow,
      _ => westernDigits(DateFormat.MMMEd(language).format(entry.date)),
    };

    final times = _times(entry);
    return times == null ? day : '$day  $times';
  }

  String? _times(RosterEntry entry) {
    if (entry.start == null || entry.end == null) return null;
    return ltrIsolate('${formatTimeOfDay(entry.start!)} — ${formatTimeOfDay(entry.end!)}');
  }

  String _subtitle(BuildContext context, NextShift shift) {
    final l10n = AppLocalizations.of(context)!;
    final length = shift.entry.length;
    // The translated length leads so an Arabic line starts on a translated word rather than on a
    // Latin unit name; each Latin run is isolated so bidi cannot take it apart.
    final parts = [
      if (length != null) l10n.shiftLength(_hours(length)),
      if (shift.entry.shiftName.isNotEmpty) ltrIsolate(shift.entry.shiftName),
      if (shift.unitName.isNotEmpty) ltrIsolate(shift.unitName),
    ];
    return parts.join(' · ');
  }

  /// 12h prints as "12", 7h30 as "7.5" -- a trailing ".0" on a whole number reads like a defect.
  String _hours(Duration length) {
    final hours = length.inMinutes / 60;
    return hours == hours.roundToDouble()
        ? hours.toStringAsFixed(0)
        : hours.toStringAsFixed(1);
  }
}

class _LeaveBalanceCard extends StatelessWidget {
  const _LeaveBalanceCard({required this.balance});

  final LeaveBalance? balance;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);

    // The balance has been a number with nowhere to go for as long as this card has existed.
    // Tapping it opens what it is for: what has already been asked, and asking again.
    return Card(
      margin: EdgeInsets.zero,
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: () => context.go(LeavePage.path),
        child: Padding(
          padding: const EdgeInsets.all(18),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(l10n.leaveBalance, style: theme.textTheme.labelLarge),
                    const SizedBox(height: 2),
                    Text(
                      balance?.leaveTypeName.isNotEmpty == true
                          ? balance!.leaveTypeName
                          : l10n.noLeaveBalance,
                      style: theme.textTheme.bodySmall
                          ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
                    ),
                  ],
                ),
              ),
              if (balance != null)
                Row(
                  crossAxisAlignment: CrossAxisAlignment.baseline,
                  textBaseline: TextBaseline.alphabetic,
                  children: [
                    Text(
                      _days(balance!.remainingDays),
                      style: theme.textTheme.displaySmall?.copyWith(
                        fontWeight: FontWeight.w700,
                        color: theme.colorScheme.primary,
                      ),
                    ),
                    const SizedBox(width: 6),
                    Text(l10n.daysUnit, style: theme.textTheme.bodySmall),
                  ],
                ),
            ],
          ),
        ),
      ),
    );
  }

  String _days(double value) =>
      value == value.roundToDouble() ? value.toStringAsFixed(0) : value.toStringAsFixed(1);
}

class _CredentialWarning extends StatelessWidget {
  const _CredentialWarning({required this.credential, required this.now});

  final EmployeeCredential credential;
  final DateTime now;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final days = credential.daysUntilExpiry(now) ?? 0;
    final name = credentialCategoryName(credential.category, l10n);

    return Card(
      margin: EdgeInsets.zero,
      color: warningFill,
      child: Padding(
        padding: const EdgeInsets.all(18),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Icon(Icons.warning_amber_rounded, color: warningInk),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    days == 0 ? l10n.credentialExpiresToday(name) : l10n.credentialExpiresIn(name, days),
                    style: theme.textTheme.titleSmall?.copyWith(
                      fontWeight: FontWeight.w700,
                      color: warningInk,
                    ),
                  ),
                  const SizedBox(height: 4),
                  Text(
                    l10n.credentialExpiryConsequence,
                    style: theme.textTheme.bodySmall
                        ?.copyWith(color: warningInk),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _PreferencesTile extends StatelessWidget {
  const _PreferencesTile({required this.submitted});

  final bool submitted;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return Card(
      margin: EdgeInsets.zero,
      child: ListTile(
        leading: const Icon(Icons.event_available_outlined),
        title: Text(l10n.openPreferences),
        subtitle: Text(submitted ? l10n.preferencesOnFile : l10n.preferencesNotSubmitted),
        trailing: const Icon(Icons.chevron_right),
        onTap: () => context.go('/preferences'),
      ),
    );
  }
}

class _ManagerTile extends StatelessWidget {
  const _ManagerTile({required this.icon, required this.label, required this.route});

  final IconData icon;
  final String label;
  final String route;

  @override
  Widget build(BuildContext context) => Card(
        margin: EdgeInsets.zero,
        child: ListTile(
          leading: Icon(icon),
          title: Text(label),
          trailing: const Icon(Icons.chevron_right),
          onTap: () => context.go(route),
        ),
      );
}

class _MyAttendanceTile extends StatelessWidget {
  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return Card(
      margin: EdgeInsets.zero,
      child: ListTile(
        leading: const Icon(Icons.fact_check_outlined),
        title: Text(l10n.myAttendanceTile),
        subtitle: Text(l10n.myAttendanceSubtitle),
        trailing: const Icon(Icons.chevron_right),
        onTap: () => context.go(MyAttendancePage.path),
      ),
    );
  }
}

class _OvertimeTile extends StatelessWidget {
  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return Card(
      margin: EdgeInsets.zero,
      child: ListTile(
        leading: const Icon(Icons.more_time_outlined),
        title: Text(l10n.overtimeTile),
        subtitle: Text(l10n.overtimeSubtitle),
        trailing: const Icon(Icons.chevron_right),
        onTap: () => context.go(OvertimePage.path),
      ),
    );
  }
}

class _OpenShiftsTile extends StatelessWidget {
  const _OpenShiftsTile({required this.count});

  final int count;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return Card(
      margin: EdgeInsets.zero,
      child: ListTile(
        leading: const Icon(Icons.pan_tool_outlined),
        title: Text(l10n.openShiftsTile),
        subtitle: Text(westernDigits(l10n.openShiftsCount(count))),
        trailing: const Icon(Icons.chevron_right),
        onTap: () => context.go(OpenShiftsPage.path),
      ),
    );
  }
}

class _PayslipTile extends StatelessWidget {
  const _PayslipTile({required this.count});

  final int count;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return Card(
      margin: EdgeInsets.zero,
      child: ListTile(
        leading: const Icon(Icons.receipt_long_outlined),
        title: Text(l10n.payslips),
        subtitle: Text(count == 0 ? l10n.payslipsNone : l10n.payslipsCount(count)),
      ),
    );
  }
}
