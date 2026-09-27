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

    return Card(
      margin: EdgeInsets.zero,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(14),
        side: BorderSide(color: blocked ? unavailableInk : theme.colorScheme.outlineVariant),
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
                  label: Text(blocked ? l10n.poolBlocked : l10n.poolEligible),
                  visualDensity: VisualDensity.compact,
                  backgroundColor: blocked ? unavailableFill : shiftFill,
                  side: BorderSide(color: blocked ? unavailableInk : shiftInk),
                  labelStyle: theme.textTheme.labelMedium
                      ?.copyWith(color: blocked ? unavailableInk : shiftInk),
                ),
              ],
            ),
            // The reason is the point of showing a blocked member at all: "one expired competency"
            // is a thing somebody can fix before the shift.
            for (final reason in member.gapReasons) ...[
              const SizedBox(height: 6),
              Text(
                ltrIsolate(reason),
                style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
              ),
            ],
          ],
        ),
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
