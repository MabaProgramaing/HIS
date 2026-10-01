import '../../app/app_nav_bar.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../../app/ui.dart';
import '../home/ess_models.dart';
import '../overtime/overtime_controller.dart';
import '../overtime/overtime_page.dart';
import 'approval_models.dart';
import 'approvals_controller.dart';

/// What a manager opens a phone for: the queue of decisions waiting on them.
///
/// Oldest first, because the request that has waited longest is the one someone is chasing. There
/// is deliberately no approve-everything button: each row carries the reason it was raised, and a
/// control whose whole purpose is to clear the list without reading them is not one this screen
/// should offer for leave and overtime.
class ApprovalsPage extends ConsumerStatefulWidget {
  static const path = '/approvals';

  const ApprovalsPage({super.key});

  @override
  ConsumerState<ApprovalsPage> createState() => _ApprovalsPageState();
}

class _ApprovalsPageState extends ConsumerState<ApprovalsPage> {
  ApprovalKind? _filter;
  final _deciding = <String>{};

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final languageTag = Localizations.localeOf(context).toString();
    final pending = ref.watch(pendingApprovalsProvider(languageTag));

    return Scaffold(
      appBar: AppBar(title: Text(l10n.approvalsTitle)),
      bottomNavigationBar: const AppNavBar(),
      body: pending.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, __) => AppFailure(
          error: error,
          onRetry: () => ref.invalidate(pendingApprovalsProvider(languageTag)),
        ),
        data: (all) {
          final rows = _filter == null ? all : all.where((a) => a.kind == _filter).toList();
          return RefreshIndicator(
            onRefresh: () => ref.refresh(pendingApprovalsProvider(languageTag).future),
            child: ListView(
              padding: Shape.listPadding,
              children: [
                _Filters(
                  selected: _filter,
                  counts: {
                    for (final kind in ApprovalKind.values)
                      kind: all.where((a) => a.kind == kind).length,
                  },
                  total: all.length,
                  onSelected: (kind) => setState(() => _filter = kind),
                ),
                const SizedBox(height: Gap.lg),
                Text(
                  l10n.approvalsWaiting(rows.length),
                  style: Theme.of(context).textTheme.titleSmall,
                ),
                const SizedBox(height: Gap.md),
                if (rows.isEmpty)
                  Padding(
                    padding: const EdgeInsets.only(top: 48),
                    child: Text(
                      l10n.approvalsNone,
                      textAlign: TextAlign.center,
                      style: Theme.of(context).textTheme.bodyLarge,
                    ),
                  ),
                for (final approval in rows) ...[
                  _ApprovalCard(
                    approval: approval,
                    busy: _deciding.contains(approval.id),
                    onApprove: () => _decide(approval, approve: true),
                    onReject: () => _reject(approval),
                  ),
                  const SizedBox(height: Gap.md),
                ],
                Text(
                  l10n.approvalsTeamOnly,
                  style: Theme.of(context).textTheme.bodySmall?.copyWith(
                        color: Theme.of(context).colorScheme.onSurfaceVariant,
                      ),
                ),
              ],
            ),
          );
        },
      ),
    );
  }

  Future<void> _reject(PendingApproval approval) async {
    final l10n = AppLocalizations.of(context)!;
    final reason = await showDialog<String>(
      context: context,
      builder: (context) => _ReasonDialog(title: l10n.rejectReasonTitle),
    );

    // A rejection the employee cannot make sense of is the same as no answer, and the leave
    // endpoint refuses one without a reason anyway.
    if (reason == null || reason.trim().isEmpty) return;
    await _decide(approval, approve: false, reason: reason.trim());
  }

  Future<void> _decide(PendingApproval approval, {required bool approve, String? reason}) async {
    final l10n = AppLocalizations.of(context)!;
    final languageTag = Localizations.localeOf(context).toString();
    setState(() => _deciding.add(approval.id));

    String message;
    try {
      final repository = ref.read(approvalsRepositoryProvider);
      if (approve) {
        await repository.approve(approval, null);
        message = l10n.approvalApproved(approval.employeeName);
      } else {
        await repository.reject(approval, reason!);
        message = l10n.approvalRejected(approval.employeeName);
      }
      ref.invalidate(pendingApprovalsProvider(languageTag));
    } on DioException catch (error) {
      // A refused decision is not a failed load. The server answering at all -- 403 because
      // somebody else already settled it, 409 because it is no longer pending -- means the phone
      // reached it, and "could not load" sends the manager looking for a signal problem.
      message = error.response == null ? l10n.loadFailedOffline : l10n.approvalFailed;
    } catch (_) {
      message = l10n.approvalFailed;
    }

    if (!mounted) return;
    setState(() => _deciding.remove(approval.id));
    ScaffoldMessenger.of(context)
      ..clearSnackBars()
      ..showSnackBar(SnackBar(content: Text(message)));
  }
}

class _Filters extends StatelessWidget {
  const _Filters({
    required this.selected,
    required this.counts,
    required this.total,
    required this.onSelected,
  });

  final ApprovalKind? selected;
  final Map<ApprovalKind, int> counts;
  final int total;
  final ValueChanged<ApprovalKind?> onSelected;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final labels = {
      ApprovalKind.leave: l10n.approvalsLeave,
      ApprovalKind.attendance: l10n.approvalsAttendance,
      ApprovalKind.overtime: l10n.approvalsOvertime,
      ApprovalKind.shiftSwap: l10n.approvalsShiftSwap,
    };

    return Wrap(
      spacing: 8,
      runSpacing: 8,
      children: [
        ChoiceChip(
          label: Text('${l10n.approvalsAll} (${westernDigits('$total')})'),
          selected: selected == null,
          onSelected: (_) => onSelected(null),
        ),
        for (final entry in labels.entries)
          ChoiceChip(
            label: Text('${entry.value} (${westernDigits('${counts[entry.key] ?? 0}')})'),
            selected: selected == entry.key,
            onSelected: (_) => onSelected(entry.key),
          ),
      ],
    );
  }
}

class _ApprovalCard extends StatelessWidget {
  const _ApprovalCard({
    required this.approval,
    required this.busy,
    required this.onApprove,
    required this.onReject,
  });

  final PendingApproval approval;
  final bool busy;
  final VoidCallback onApprove;
  final VoidCallback onReject;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);

    return AppCard(
      child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                CircleAvatar(
                  backgroundColor: shiftFill,
                  child: Text(
                    ltrIsolate(approval.initials),
                    style: theme.textTheme.labelLarge?.copyWith(color: shiftInk),
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        ltrIsolate(approval.employeeName),
                        style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
                      ),
                      Text(
                        _headline(approval, l10n),
                        style: theme.textTheme.bodySmall
                            ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
                      ),
                    ],
                  ),
                ),
                if (approval.requestedAt != null)
                  Text(
                    _waited(l10n, approval.requestedAt!),
                    style: theme.textTheme.labelSmall
                        ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
                  ),
              ],
            ),
            const SizedBox(height: Gap.md),
            Text(approval.detail, style: theme.textTheme.bodyMedium),
            if (approval.counterpartyName != null)
              Text(
                approval.counterpartyShift == null
                    ? l10n.swapTo(approval.counterpartyName!)
                    : l10n.swapWith(approval.counterpartyName!, approval.counterpartyShift!),
                style: theme.textTheme.bodyMedium,
              ),
            if (approval.reason?.isNotEmpty ?? false) ...[
              const SizedBox(height: Gap.xs),
              Text(
                approval.reason!,
                style: theme.textTheme.bodySmall
                    ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
              ),
            ],
            const SizedBox(height: Gap.md),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton(
                    onPressed: busy ? null : onReject,
                    child: Text(l10n.reject),
                  ),
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: FilledButton(
                    onPressed: busy ? null : onApprove,
                    style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(44)),
                    child: busy
                        ? const SizedBox.square(
                            dimension: 18, child: CircularProgressIndicator(strokeWidth: 2))
                        : Text(l10n.approve),
                  ),
                ),
              ],
            ),
          ],
        ),
    );
  }

  /// A leave type and an attendance adjustment arrive as text somebody typed into reference data,
  /// which is isolated because it is Latin. A swap and an overtime claim arrive as the wire's enum
  /// name, which is worded here instead -- and the Arabic that comes back must not be isolated:
  /// forcing it left-to-right would reverse the words of the phrase.
  String _headline(PendingApproval approval, AppLocalizations l10n) => switch (approval.kind) {
        ApprovalKind.shiftSwap => switch (approval.headline) {
            'Swap' => l10n.swapTypeSwap,
            'Offer' => l10n.swapTypeOffer,
            'Pickup' => l10n.swapTypePickup,
            _ => approval.headline,
          },
        ApprovalKind.overtime => switch (OvertimeKind.parse(approval.headline)) {
            final kind? => kindLabel(kind, l10n),
            null => ltrIsolate(approval.headline),
          },
        _ => ltrIsolate(approval.headline),
      };

  String _waited(AppLocalizations l10n, DateTime requestedAt) {
    final days = DateTime.now().difference(requestedAt).inDays;
    return days <= 0 ? l10n.waitedToday : l10n.waitedDays(days);
  }
}

class _ReasonDialog extends StatefulWidget {
  const _ReasonDialog({required this.title});

  final String title;

  @override
  State<_ReasonDialog> createState() => _ReasonDialogState();
}

class _ReasonDialogState extends State<_ReasonDialog> {
  final _controller = TextEditingController();

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;

    return AlertDialog(
      title: Text(widget.title),
      content: TextField(
        controller: _controller,
        autofocus: true,
        maxLines: 3,
        decoration: InputDecoration(hintText: l10n.rejectReasonHint),
      ),
      actions: [
        TextButton(onPressed: () => Navigator.pop(context), child: Text(l10n.cancel)),
        FilledButton(
          onPressed: () => Navigator.pop(context, _controller.text),
          child: Text(l10n.reject),
        ),
      ],
    );
  }
}

