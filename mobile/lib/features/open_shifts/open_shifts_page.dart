import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../app/app_nav_bar.dart';
import '../../app/theme.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import 'open_shifts_controller.dart';

/// Shifts on the published roster with nobody's name on them.
///
/// The one screen here that is not about the employee's own record: it is the corridor
/// noticeboard, and the whole interaction is read a date, read a shift, put your hand up. Claiming
/// raises a request rather than filling the shift, so the row stays and says so.
class OpenShiftsPage extends ConsumerWidget {
  static const path = '/open-shifts';

  const OpenShiftsPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;
    final shifts = ref.watch(openShiftsProvider);

    return Scaffold(
      appBar: AppBar(title: Text(l10n.openShiftsTitle)),
      bottomNavigationBar: const AppNavBar(),
      body: shifts.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, __) => _Error(error: error, onRetry: () => ref.invalidate(openShiftsProvider)),
        data: (shifts) => RefreshIndicator(
          onRefresh: () => ref.refresh(openShiftsProvider.future),
          child: shifts.isEmpty
              ? _Empty(message: l10n.openShiftsNone)
              : ListView.separated(
                  padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
                  itemCount: shifts.length,
                  separatorBuilder: (_, __) => const SizedBox(height: 10),
                  itemBuilder: (context, index) => _OpenShiftCard(
                    shift: shifts[index],
                    onClaim: () => _claim(context, ref, shifts[index]),
                  ),
                ),
        ),
      ),
    );
  }

  Future<void> _claim(BuildContext context, WidgetRef ref, OpenShift shift) async {
    final l10n = AppLocalizations.of(context)!;
    final note = await showModalBottomSheet<String?>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (context) => _ClaimSheet(shift: shift),
    );

    if (note == null) return;

    String message;
    try {
      await ref.read(openShiftsRepositoryProvider).claim(shift, note.isEmpty ? null : note);
      message = l10n.claimSent;
      ref.invalidate(openShiftsProvider);
    } on DioException catch (error) {
      message = claimRefusal(error, l10n) ?? l10n.claimFailed;
    }

    if (!context.mounted) return;
    ScaffoldMessenger.of(context)
      ..clearSnackBars()
      ..showSnackBar(SnackBar(content: Text(message)));
  }
}

class _OpenShiftCard extends StatelessWidget {
  const _OpenShiftCard({required this.shift, required this.onClaim});

  final OpenShift shift;
  final VoidCallback onClaim;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();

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
                    westernDigits(DateFormat.MMMEd(language).format(shift.entry.date)),
                    style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
                  ),
                ),
                if (shift.claimed)
                  Chip(
                    label: Text(l10n.claimPending),
                    visualDensity: VisualDensity.compact,
                    backgroundColor: warningFill,
                    side: const BorderSide(color: warningInk),
                    labelStyle: theme.textTheme.labelMedium?.copyWith(color: warningInk),
                  ),
              ],
            ),
            const SizedBox(height: 4),
            Text(_shiftLine(shift), style: theme.textTheme.bodyMedium),
            Text(
              ltrIsolate(shift.unitName),
              style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
            ),
            if (!shift.claimed) ...[
              const SizedBox(height: 10),
              FilledButton(
                onPressed: onClaim,
                style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(44)),
                child: Text(l10n.claim),
              ),
            ],
          ],
        ),
      ),
    );
  }

  /// Isolated: the shift's name is Latin and the times are pure digits and a dash, which an RTL
  /// line reorders into a night shift reading as a day one.
  String _shiftLine(OpenShift shift) {
    final entry = shift.entry;
    final times = entry.start == null || entry.end == null
        ? null
        : '${formatTimeOfDay(entry.start!)} — ${formatTimeOfDay(entry.end!)}';

    return ltrIsolate(westernDigits([entry.shiftName, times].nonNulls.join(' · ')));
  }
}

/// A sheet rather than a dialog, because the point of it is to show the shift being claimed while
/// the note is written -- the confirmation is the shift, not the question.
class _ClaimSheet extends StatefulWidget {
  const _ClaimSheet({required this.shift});

  final OpenShift shift;

  @override
  State<_ClaimSheet> createState() => _ClaimSheetState();
}

class _ClaimSheetState extends State<_ClaimSheet> {
  final _note = TextEditingController();

  @override
  void dispose() {
    _note.dispose();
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
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            l10n.claimTitle,
            style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
          ),
          const SizedBox(height: 6),
          Text(
            westernDigits(DateFormat.MMMEd(language).format(widget.shift.entry.date)),
            style: theme.textTheme.bodyLarge,
          ),
          Text(
            ltrIsolate(widget.shift.entry.shiftName),
            style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
          ),
          const SizedBox(height: 14),
          TextField(
            controller: _note,
            maxLines: 2,
            decoration: InputDecoration(labelText: l10n.claimReason, border: const OutlineInputBorder()),
          ),
          const SizedBox(height: 14),
          FilledButton(
            onPressed: () => Navigator.of(context).pop(_note.text.trim()),
            style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(50)),
            child: Text(l10n.claim),
          ),
        ],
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
      padding: const EdgeInsets.fromLTRB(24, 80, 24, 24),
      children: [
        Text(message, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 16),
        Center(child: OutlinedButton(onPressed: onRetry, child: Text(l10n.retry))),
      ],
    );
  }
}
