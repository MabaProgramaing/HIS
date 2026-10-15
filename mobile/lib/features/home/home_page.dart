import '../../app/app_nav_bar.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart' show DateFormat;

import '../../core/auth/auth_controller.dart';
import '../../core/config/locale_controller.dart';
import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../../app/ui.dart';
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
          loading: () => const AppSkeleton(),
          error: (error, __) => AppFailure(
            error: error,
            onRetry: () => ref.invalidate(essHomeProvider),
          ),
          data: (data) => _HomeBody(data: data),
        ),
      ),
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

    final name = data.profile.displayName(language);

    return ListView(
      padding: const EdgeInsets.fromLTRB(16, 16, 16, 32),
      children: [
        Row(
          children: [
            InitialsAvatar(name, radius: 26),
            const SizedBox(width: Gap.md),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    isMorning(now) ? l10n.greetingMorning : l10n.greetingEvening,
                    style: theme.textTheme.bodyMedium
                        ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
                  ),
                  Text(
                    name,
                    style: theme.textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w700),
                  ),
                ],
              ),
            ),
          ],
        ),
        const SizedBox(height: Gap.xl),

        // The glance: what is true right now. No heading -- these are the reason the screen was
        // opened, and a label above them would only delay reading them.
        _NextShiftCard(shift: data.nextShift),
        // Above the balance: a licence about to lapse is the one thing on this screen that gets
        // worse if it is read second.
        if (data.expiringCredential != null) ...[
          const SizedBox(height: Gap.md),
          _CredentialWarning(credential: data.expiringCredential!, now: now),
        ],
        const SizedBox(height: Gap.md),
        _LeaveBalanceCard(balance: data.leave),

        // Everything the employee can ask for or look up about themselves, as a grid: ten rows in
        // one stack is a list to search, and a grid is a set of places to choose between.
        SectionHeading(l10n.sectionMine),
        TileGrid(
          children: [
            // Only when there is something on the noticeboard. A tile that says "none" every day
            // is a tile that stops being read on the day it says three.
            if (data.openShiftCount > 0)
              ActionTile(
                icon: Icons.pan_tool_outlined,
                label: l10n.openShiftsTile,
                note: westernDigits(l10n.openShiftsCount(data.openShiftCount)),
                badge: data.openShiftCount,
                onTap: () => context.go(OpenShiftsPage.path),
              ),
            // Not a repeat of the navigation bar's "attendance": that one is the manager's view of
            // their team, and this is the employee's own week -- the only place they can say the
            // system got a day wrong.
            ActionTile(
              icon: Icons.fact_check_outlined,
              label: l10n.myAttendanceTile,
              note: l10n.myAttendanceSubtitle,
              onTap: () => context.go(MyAttendancePage.path),
            ),
            ActionTile(
              icon: Icons.more_time_outlined,
              label: l10n.overtimeTile,
              note: l10n.overtimeSubtitle,
              onTap: () => context.go(OvertimePage.path),
            ),
            // A manager reaches their preferences from the navigation bar, so putting them here
            // too would give one screen two doors.
            if (!data.managesATeam)
              ActionTile(
                icon: Icons.event_available_outlined,
                label: l10n.openPreferences,
                note: data.preferencesOnFile
                    ? l10n.preferencesOnFile
                    : l10n.preferencesNotSubmitted,
                onTap: () => context.go('/preferences'),
              ),
            // A count with nowhere to open yet, drawn inert so it does not promise a viewer.
            ActionTile(
              icon: Icons.receipt_long_outlined,
              label: l10n.payslips,
              note: data.payslipCount == 0
                  ? l10n.payslipsNone
                  : l10n.payslipsCount(data.payslipCount),
            ),
          ],
        ),

        // The manager's own tiles. The bar has no room for them: Material stops at five
        // destinations, and of a manager's screens these are the three opened least often.
        // Service breaks would have stayed here regardless -- it is the one screen that writes
        // something irreversible, and it is worth opening on purpose rather than by mis-tap.
        if (data.managesATeam) ...[
          SectionHeading(l10n.sectionTeam),
          AppTile(
            icon: Icons.badge_outlined,
            label: l10n.openEmployee,
            onTap: () => context.go('/employee'),
          ),
          const SizedBox(height: Gap.md),
          AppTile(
            icon: Icons.swap_horiz_outlined,
            label: l10n.openPool,
            onTap: () => context.go('/staffing-pool'),
          ),
          const SizedBox(height: Gap.md),
          AppTile(
            icon: Icons.event_busy_outlined,
            label: l10n.openBreaks,
            onTap: () => context.go('/service-breaks'),
          ),
        ],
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
    final entry = shift?.entry;
    final night = entry?.start != null && entry!.start!.inHours >= 18;

    return SurfaceCard(
      fill: shiftFill,
      child: Padding(
        padding: const EdgeInsets.all(18),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                  decoration: BoxDecoration(
                    color: shiftInk.withValues(alpha: 0.08),
                    borderRadius: BorderRadius.circular(Shape.pillRadius),
                  ),
                  child: Text(
                    l10n.nextShift,
                    style: theme.textTheme.labelLarge?.copyWith(color: shiftInk),
                  ),
                ),
                const Spacer(),
                if (shift != null)
                  Icon(
                    night ? Icons.dark_mode_outlined : Icons.light_mode_outlined,
                    color: shiftInk,
                  ),
              ],
            ),
            const SizedBox(height: Gap.md),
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
              const SizedBox(height: Gap.xs),
              Text(
                _subtitle(context, shift!),
                style: theme.textTheme.bodyMedium?.copyWith(color: shiftInk),
              ),
              if (entry!.start != null && entry.end != null) ...[
                const SizedBox(height: Gap.lg),
                _DayTimeline(start: entry.start!, end: entry.end!),
              ],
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

/// The shift drawn on a 24-hour bar, so "07:00 -- 19:00" and "19:00 -- 07:00" look as different as
/// they are. Time runs left to right in both languages, like the times printed above it.
class _DayTimeline extends StatelessWidget {
  const _DayTimeline({required this.start, required this.end});

  final Duration start;
  final Duration end;

  @override
  Widget build(BuildContext context) {
    final label = Theme.of(context).textTheme.labelSmall?.copyWith(color: shiftInk);
    final from = start.inMinutes / (24 * 60);
    final to = end.inMinutes / (24 * 60);

    // A night shift is two runs on the bar: from its start to midnight, and from midnight on.
    final runs = to > from ? [(from, to)] : [(from, 1.0), (0.0, to)];

    return Directionality(
      textDirection: TextDirection.ltr,
      child: Column(
        children: [
          SizedBox(
            height: 8,
            child: LayoutBuilder(
              builder: (context, box) => Stack(
                children: [
                  Container(
                    decoration: BoxDecoration(
                      color: shiftInk.withValues(alpha: 0.12),
                      borderRadius: BorderRadius.circular(4),
                    ),
                  ),
                  for (final (a, b) in runs)
                    Positioned(
                      left: box.maxWidth * a,
                      width: box.maxWidth * (b - a),
                      top: 0,
                      bottom: 0,
                      child: Container(
                        decoration: BoxDecoration(
                          color: shiftInk,
                          borderRadius: BorderRadius.circular(4),
                        ),
                      ),
                    ),
                ],
              ),
            ),
          ),
          const SizedBox(height: Gap.xs),
          Row(
            children: [
              Text('00:00', style: label),
              const Spacer(),
              Text('12:00', style: label),
              const Spacer(),
              Text('24:00', style: label),
            ],
          ),
        ],
      ),
    );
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
    return AppCard(
      onTap: () => context.go(LeavePage.path),
      child: Row(
            children: [
              const IconBadge(Icons.beach_access_outlined),
              const SizedBox(width: Gap.md),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(l10n.leaveBalance, style: theme.textTheme.labelLarge),
                    const SizedBox(height: Gap.xs),
                    Text(
                      balance?.leaveTypeName.isNotEmpty == true
                          ? balance!.displayName(
                              Localizations.localeOf(context).languageCode)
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
                    const SizedBox(width: Gap.sm),
                    Text(l10n.daysUnit, style: theme.textTheme.bodySmall),
                  ],
                ),
              const SizedBox(width: Gap.sm),
              Icon(Icons.chevron_right, color: theme.colorScheme.onSurfaceVariant),
            ],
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

    return SurfaceCard(
      fill: warningFill,
      outline: warningInk.withValues(alpha: 0.25),
      child: Padding(
        padding: Shape.cardPadding,
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              width: 40,
              height: 40,
              decoration: BoxDecoration(
                color: warningInk.withValues(alpha: 0.1),
                borderRadius: BorderRadius.circular(Shape.cellRadius),
              ),
              child: const Icon(Icons.warning_amber_rounded, color: warningInk),
            ),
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
                  const SizedBox(height: Gap.xs),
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