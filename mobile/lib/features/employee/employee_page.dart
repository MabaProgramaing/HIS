import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../app/app_nav_bar.dart';
import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import 'employee_controller.dart';

/// An employee's file, for the HR specialist who is standing next to them.
///
/// The thing it exists to say is whether this person can start: an onboarding case with a mandatory
/// task still open refuses activation, by hand and for the scheduled job that activates
/// pre-employment staff on their start date. That refusal is shown as what it is -- with the task
/// holding it named -- rather than as a button that fails when pressed.
class EmployeePage extends ConsumerStatefulWidget {
  static const path = '/employee';

  const EmployeePage({super.key});

  @override
  ConsumerState<EmployeePage> createState() => _EmployeePageState();
}

class _EmployeePageState extends ConsumerState<EmployeePage> {
  EmployeeProfile? _selected;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final team = ref.watch(employeeTeamProvider);

    return Scaffold(
      appBar: AppBar(title: Text(l10n.employeeTitle)),
      bottomNavigationBar: const AppNavBar(),
      body: team.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, __) => _Error(error: error, onRetry: () => ref.invalidate(employeeTeamProvider)),
        data: (members) {
          if (members.isEmpty) return _Empty(message: l10n.employeeNoTeam);
          final selected = _selected ?? members.first;

          return ListView(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
            children: [
              DropdownButtonFormField<String>(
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
                  if (match != null) setState(() => _selected = match);
                },
              ),
              const SizedBox(height: 16),
              _File(profile: selected),
            ],
          );
        },
      ),
    );
  }
}

class _File extends ConsumerWidget {
  const _File({required this.profile});

  final EmployeeProfile profile;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final file = ref.watch(employeeFileProvider(profile));

    return file.when(
      loading: () => const Padding(
        padding: EdgeInsets.only(top: 48),
        child: Center(child: CircularProgressIndicator()),
      ),
      error: (error, __) =>
          _Error(error: error, onRetry: () => ref.invalidate(employeeFileProvider(profile))),
      data: (file) => Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          _Header(file: file),
          if (file.activationBlocked) ...[
            const SizedBox(height: 14),
            _ActivationBlocked(onboarding: file.onboarding!),
          ],
          if (file.onboarding != null) ...[
            const SizedBox(height: 14),
            _Onboarding(onboarding: file.onboarding!),
          ],
          const SizedBox(height: 14),
          _Credentials(credentials: file.credentials),
          const SizedBox(height: 14),
          _ServiceBreaks(count: file.serviceBreaks),
        ],
      ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.file});

  final EmployeeFile file;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();
    final hire = file.profile.hireDate;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          ltrIsolate(file.profile.name),
          style: theme.textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w700),
        ),
        const SizedBox(height: 4),
        Text(
          [
            ltrIsolate(file.profile.employeeNumber),
            if (hire != null) l10n.employeeStarts(westernDigits(DateFormat.yMMMd(language).format(hire))),
          ].join(' · '),
          style: theme.textTheme.bodyMedium?.copyWith(color: theme.colorScheme.onSurfaceVariant),
        ),
        const SizedBox(height: 8),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: Chip(
            visualDensity: VisualDensity.compact,
            label: Text(file.profile.isActive ? l10n.employeeActive : l10n.employeeInactive),
            backgroundColor: file.profile.isActive ? shiftFill : warningFill,
            side: BorderSide(color: file.profile.isActive ? shiftInk : warningInk),
            labelStyle: theme.textTheme.labelMedium
                ?.copyWith(color: file.profile.isActive ? shiftInk : warningInk),
          ),
        ),
      ],
    );
  }
}

class _ActivationBlocked extends StatelessWidget {
  const _ActivationBlocked({required this.onboarding});

  final OnboardingCase onboarding;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final blockers = onboarding.blockers;

    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(color: unavailableFill, borderRadius: BorderRadius.circular(14)),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Icon(Icons.block_outlined, color: unavailableInk),
              const SizedBox(width: 10),
              Expanded(
                child: Text(
                  l10n.employeeActivationBlocked,
                  style: theme.textTheme.titleSmall
                      ?.copyWith(fontWeight: FontWeight.w700, color: unavailableInk),
                ),
              ),
            ],
          ),
          const SizedBox(height: 6),
          // Naming the task is the whole point: "blocked" alone sends someone hunting.
          for (final blocker in blockers)
            Padding(
              padding: const EdgeInsets.only(top: 2),
              child: Text('• ${ltrIsolate(blocker.name)}',
                  style: theme.textTheme.bodySmall?.copyWith(color: unavailableInk)),
            ),
          const SizedBox(height: 6),
          Text(
            l10n.employeeActivationBlockedScope,
            style: theme.textTheme.bodySmall?.copyWith(color: unavailableInk),
          ),
        ],
      ),
    );
  }
}

class _Onboarding extends StatelessWidget {
  const _Onboarding({required this.onboarding});

  final OnboardingCase onboarding;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);

    return Card(
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(child: Text(l10n.employeeOnboarding, style: theme.textTheme.titleMedium)),
                Text(
                  ltrIsolate(westernDigits('${onboarding.completed} / ${onboarding.tasks.length}')),
                  // One line: the spaces around the slash are wrap opportunities, and the count
                  // broke across two lines beside a short heading.
                  maxLines: 1,
                  softWrap: false,
                  style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
                ),
              ],
            ),
            const SizedBox(height: 10),
            for (final task in onboarding.tasks)
              Padding(
                padding: const EdgeInsets.only(bottom: 8),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(child: Text(ltrIsolate(task.name), style: theme.textTheme.bodyMedium)),
                    const SizedBox(width: 8),
                    _TaskChip(task: task),
                  ],
                ),
              ),
            if (onboarding.tasks.any((t) => t.isSkipped)) ...[
              const SizedBox(height: 4),
              // Worth saying out loud: the gate treats a skipped mandatory task as satisfied, and
              // nothing anywhere records who decided that or why.
              Text(
                l10n.employeeSkippedCounts,
                style: theme.textTheme.bodySmall?.copyWith(color: warningInk),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

class _TaskChip extends StatelessWidget {
  const _TaskChip({required this.task});

  final OnboardingTask task;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);

    final (label, fill, ink) = switch (task) {
      _ when task.isDone => (l10n.taskDone, shiftFill, shiftInk),
      _ when task.isSkipped => (l10n.taskSkipped, warningFill, warningInk),
      _ when task.isMandatory => (l10n.taskMandatoryPending, unavailableFill, unavailableInk),
      _ => (l10n.taskPending, theme.colorScheme.surfaceContainerHighest, theme.colorScheme.onSurface),
    };

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 4),
      decoration: BoxDecoration(color: fill, borderRadius: BorderRadius.circular(8)),
      child: Text(label, style: theme.textTheme.labelSmall?.copyWith(color: ink)),
    );
  }
}

class _Credentials extends StatelessWidget {
  const _Credentials({required this.credentials});

  final List<EmployeeCredential> credentials;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();
    final now = DateTime.now();

    return Card(
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(l10n.employeeCredentials, style: theme.textTheme.titleMedium),
            const SizedBox(height: 8),
            if (credentials.isEmpty)
              Text(l10n.employeeNoCredentials,
                  style: theme.textTheme.bodySmall
                      ?.copyWith(color: theme.colorScheme.onSurfaceVariant))
            else
              for (final credential in credentials)
                Padding(
                  padding: const EdgeInsets.only(bottom: 6),
                  child: Row(
                    children: [
                      Expanded(
                        child: Text(ltrIsolate(credential.credentialNumber),
                            style: theme.textTheme.bodyMedium),
                      ),
                      Text(
                        _expiry(l10n, credential, now, language),
                        style: theme.textTheme.labelMedium?.copyWith(
                          color: _isSoon(credential, now)
                              ? warningInk
                              : theme.colorScheme.onSurfaceVariant,
                        ),
                      ),
                    ],
                  ),
                ),
          ],
        ),
      ),
    );
  }

  bool _isSoon(EmployeeCredential credential, DateTime now) {
    final days = credential.daysUntilExpiry(now);
    return days != null && days >= 0 && days <= 30;
  }

  String _expiry(AppLocalizations l10n, EmployeeCredential credential, DateTime now, String language) {
    final expiry = credential.expiry;
    if (expiry == null) return l10n.employeeNoExpiry;
    final days = credential.daysUntilExpiry(now) ?? 0;
    if (days < 0) return l10n.employeeExpired;
    return _isSoon(credential, now)
        ? l10n.employeeExpiresInDays(days)
        : westernDigits(DateFormat.yMMM(language).format(expiry));
  }
}

class _ServiceBreaks extends StatelessWidget {
  const _ServiceBreaks({required this.count});

  final int count;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return Card(
      margin: EdgeInsets.zero,
      child: ListTile(
        leading: const Icon(Icons.event_busy_outlined),
        title: Text(l10n.employeeServiceBreaks),
        subtitle: Text(count == 0 ? l10n.breakNone : l10n.employeeBreakCount(count)),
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
      shrinkWrap: true,
      padding: const EdgeInsets.fromLTRB(24, 48, 24, 24),
      children: [
        Text(message, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 16),
        Center(child: OutlinedButton(onPressed: onRetry, child: Text(l10n.retry))),
      ],
    );
  }
}
