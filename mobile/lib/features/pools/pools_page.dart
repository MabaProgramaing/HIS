import '../../app/app_nav_bar.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import 'pools_controller.dart';

/// Spec §163's eligibility check, which had nine endpoints behind it and nothing calling the one
/// that matters. Pick a department, see which of the pool's members can actually cover it today.
///
/// Members who cannot are listed with the reason rather than filtered out: "nobody is available"
/// and "three people are one expired competency away" call for different things from whoever is
/// looking, and hiding the second makes it look like the first.
class PoolsPage extends ConsumerStatefulWidget {
  static const path = '/staffing-pool';

  const PoolsPage({super.key});

  @override
  ConsumerState<PoolsPage> createState() => _PoolsPageState();
}

class _PoolsPageState extends ConsumerState<PoolsPage> {
  String? _departmentId;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final pool = ref.watch(activePoolProvider);

    return Scaffold(
      appBar: AppBar(title: Text(l10n.poolTitle)),
      bottomNavigationBar: const AppNavBar(),
      body: pool.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, __) => _Error(error: error, onRetry: () => ref.invalidate(activePoolProvider)),
        data: (pool) {
          if (pool == null) return _Empty(message: l10n.poolNone);
          if (pool.departments.isEmpty) return _Empty(message: l10n.poolNoDepartments);

          final selected = _departmentId ?? pool.departments.first.id;
          return ListView(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
            children: [
              _PoolHeader(pool: pool),
              const SizedBox(height: 14),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [
                  for (final department in pool.departments)
                    ChoiceChip(
                      label: Text(ltrIsolate(department.name)),
                      selected: department.id == selected,
                      onSelected: (_) => setState(() => _departmentId = department.id),
                    ),
                ],
              ),
              const SizedBox(height: 16),
              _Eligibility(poolId: pool.id, orgUnitId: selected),
            ],
          );
        },
      ),
    );
  }
}

class _PoolHeader extends StatelessWidget {
  const _PoolHeader({required this.pool});

  final StaffingPool pool;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          ltrIsolate(pool.name),
          style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
        ),
        const SizedBox(height: 4),
        Text(
          '${l10n.poolMembers(pool.memberCount)} · ${l10n.poolDepartments(pool.departments.length)}',
          style: theme.textTheme.bodyMedium?.copyWith(color: theme.colorScheme.onSurfaceVariant),
        ),
      ],
    );
  }
}

class _Eligibility extends ConsumerWidget {
  const _Eligibility({required this.poolId, required this.orgUnitId});

  final String poolId;
  final String orgUnitId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final key = (poolId: poolId, orgUnitId: orgUnitId);
    final result = ref.watch(eligibilityProvider(key));

    return result.when(
      loading: () => const Padding(
        padding: EdgeInsets.only(top: 48),
        child: Center(child: CircularProgressIndicator()),
      ),
      error: (error, __) => _Error(error: error, onRetry: () => ref.invalidate(eligibilityProvider(key))),
      data: (eligibility) {
        final allPass = eligibility.passing == eligibility.members.length;
        return Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Container(
              padding: const EdgeInsets.all(16),
              decoration: BoxDecoration(
                color: allPass ? shiftFill : theme.colorScheme.surfaceContainerHighest,
                borderRadius: BorderRadius.circular(14),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    // Isolated: a bare "1 / 2" is all neutrals and digits, which an RTL line
                    // reorders into "2 / 1" -- the opposite claim.
                    ltrIsolate(westernDigits('${eligibility.passing} / ${eligibility.members.length}')),
                    style: theme.textTheme.headlineSmall?.copyWith(
                      fontWeight: FontWeight.w700,
                      color: allPass ? shiftInk : theme.colorScheme.onSurface,
                    ),
                  ),
                  Text(
                    l10n.poolPassing(ltrIsolate(eligibility.departmentName)),
                    style: theme.textTheme.bodyMedium
                        ?.copyWith(color: allPass ? shiftInk : theme.colorScheme.onSurface),
                  ),
                  const SizedBox(height: 4),
                  Text(
                    allPass ? l10n.poolAllPass : l10n.poolBlockedShown,
                    style: theme.textTheme.bodySmall
                        ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
                  ),
                  // "Everyone is eligible" is true and not the whole answer when two of them lose
                  // a licence this month -- which is the difference between a roster that holds
                  // and one that falls apart in three weeks.
                  if (eligibility.warned > 0)
                    Text(
                      l10n.poolWarnedCount(eligibility.warned),
                      style: theme.textTheme.bodySmall?.copyWith(color: warningInk),
                    ),
                ],
              ),
            ),
            const SizedBox(height: 12),
            for (final member in eligibility.members) ...[
              _MemberCard(member: member),
              const SizedBox(height: 10),
            ],
          ],
        );
      },
    );
  }
}

class _MemberCard extends StatelessWidget {
  const _MemberCard({required this.member});

  final EligibilityMember member;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final blocked = !member.isEligible;
    final warned = member.isWarned;

    final (verdict, ink, fill) = switch ((blocked, warned)) {
      (true, _) => (l10n.poolBlocked, unavailableInk, unavailableFill),
      (false, true) => (l10n.poolWarned, warningInk, warningFill),
      (false, false) => (l10n.poolEligible, shiftInk, shiftFill),
    };

    return Card(
      margin: EdgeInsets.zero,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(14),
        side: BorderSide(
          color: blocked || warned ? ink : theme.colorScheme.outlineVariant,
        ),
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
                    ltrIsolate(member.employeeName),
                    style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
                  ),
                ),
                Chip(
                  label: Text(verdict),
                  visualDensity: VisualDensity.compact,
                  backgroundColor: fill,
                  side: BorderSide(color: ink),
                  labelStyle: theme.textTheme.labelMedium?.copyWith(color: ink),
                ),
              ],
            ),
            // The reason is the point of showing a blocked member at all: "one expired competency"
            // is a thing somebody can fix before the shift.
            for (final gap in member.gaps) ...[
              const SizedBox(height: 6),
              Text(
                _gap(gap, l10n),
                style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
              ),
            ],
            // Carried in the member's own colour so a card that is amber at a glance says why
            // without being opened.
            for (final warning in member.warnings) ...[
              const SizedBox(height: 6),
              Text(
                _warning(warning, l10n),
                style: theme.textTheme.bodySmall?.copyWith(color: warningInk),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

/// A credential's requirement is an enum name the app translates; a competency's is a row somebody
/// typed into the master data, shown as written because it is a name, not a term.
///
/// Neither is wrapped in an LTR isolate. A run of Latin inside an Arabic sentence already lays out
/// correctly on its own, and a competency named in Arabic -- which the master data allows -- would
/// be taken apart word by word by an isolate. The isolate belongs on runs that are purely numeric,
/// like "1 / 2", where the characters carry no direction of their own.
String _gap(EligibilityGap gap, AppLocalizations l10n) => switch (gap.kind) {
      RequirementKind.credential =>
        l10n.poolGapCredential(credentialCategoryName(gap.requirement, l10n)),
      RequirementKind.competency => l10n.poolGapCompetency(gap.requirement),
    };

String _warning(EligibilityWarning warning, AppLocalizations l10n) => switch (warning.kind) {
      RequirementKind.credential => l10n.poolWarningCredential(
          credentialCategoryName(warning.requirement, l10n), warning.daysRemaining),
      RequirementKind.competency =>
        l10n.poolWarningCompetency(warning.requirement, warning.daysRemaining),
    };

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
