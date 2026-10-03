import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../app/theme.dart';
import '../../app/ui.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import 'leave_controller.dart';
import 'leave_models.dart';

/// The leave balance on the home screen was a number with nowhere to go. This is where it goes.
///
/// One screen rather than two: what has already been asked for is most of the context for asking
/// again -- "I already have the 12th off" is the thing you check before requesting the 14th -- so
/// the list is the screen and the form arrives over it.
class LeavePage extends ConsumerWidget {
  static const path = '/leave';

  const LeavePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;
    final data = ref.watch(leaveScreenProvider);

    return AsyncScreen<LeaveScreenData>(
      title: l10n.leaveTitle,
      provider: leaveScreenProvider,
      emptyWhen: (data) => data.requests.isEmpty,
      emptyMessage: l10n.leaveNoRequests,
      floatingActionButton: data.hasValue && data.value!.types.isNotEmpty
          ? FloatingActionButton.extended(
              onPressed: () => _openForm(context, ref, data.value!),
              icon: const Icon(Icons.add),
              label: Text(l10n.leaveNew),
            )
          : null,
      builder: (context, data) => CardList(
        itemCount: data.requests.length,
        itemBuilder: (context, index) => _RequestCard(
          request: data.requests[index],
          typeName: data.nameFor(
            data.requests[index],
            Localizations.localeOf(context).toString(),
          ),
          onCancel: () => _cancel(context, ref, data.requests[index]),
        ),
      ),
    );
  }

  Future<void> _openForm(BuildContext context, WidgetRef ref, LeaveScreenData data) async {
    final sent = await showModalBottomSheet<bool>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (context) => _RequestForm(data: data),
    );

    if (sent == true) ref.invalidate(leaveScreenProvider);
  }

  Future<void> _cancel(BuildContext context, WidgetRef ref, MyLeaveRequest request) async {
    final l10n = AppLocalizations.of(context)!;
    final confirmed = await showDialog<String?>(
      context: context,
      builder: (context) => _CancelDialog(request: request),
    );

    if (confirmed == null) return;

    String message;
    try {
      await ref.read(leaveRepositoryProvider).cancel(request, confirmed.isEmpty ? null : confirmed);
      message = l10n.leaveCancelled;
      ref.invalidate(leaveScreenProvider);
    } on DioException catch (error) {
      message = leaveRefusal(error, l10n) ?? l10n.leaveSubmitFailed;
    }

    if (!context.mounted) return;
    ScaffoldMessenger.of(context)
      ..clearSnackBars()
      ..showSnackBar(SnackBar(content: Text(message)));
  }
}

class _RequestCard extends StatelessWidget {
  const _RequestCard({required this.request, required this.typeName, required this.onCancel});

  final MyLeaveRequest request;

  /// Resolved from the catalog by the screen, because the request payload only knows the English
  /// name and the picker that created it showed the Arabic one.
  final String typeName;

  final VoidCallback onCancel;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final language = Localizations.localeOf(context).toString();
    final (label, tone) = _verdict(request, l10n);

    return AppCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          CardHeader(title: typeName, trailing: StatusChip(label: label, tone: tone)),
          const SizedBox(height: Gap.sm),
          Text(_dates(request, language), style: theme.textTheme.bodyMedium),
          CardNote(_charged(request, l10n)),
          if (request.reason?.isNotEmpty ?? false) ...[
            const SizedBox(height: Gap.xs),
            CardNote(request.reason!),
          ],
          // Why it was refused is the only part of a rejection worth carrying to a phone.
          if (request.isRejected && (request.rejectionReason?.isNotEmpty ?? false)) ...[
            const SizedBox(height: Gap.xs),
            CardNote(request.rejectionReason!, tone: StatusTone.blocked),
          ],
          if (request.canCancel(DateTime.now())) ...[
            const SizedBox(height: Gap.md),
            Align(
              alignment: AlignmentDirectional.centerStart,
              child: OutlinedButton(onPressed: onCancel, child: Text(l10n.leaveCancelTitle)),
            ),
          ],
        ],
      ),
    );
  }

  String _dates(MyLeaveRequest request, String language) {
    final format = DateFormat.MMMd(language);

    return westernDigits(
      request.startDate == request.endDate
          ? format.format(request.startDate)
          : '${format.format(request.startDate)} — ${format.format(request.endDate)}',
    );
  }

  /// What the server actually charged, on its own line.
  ///
  /// Not joined to the dates with a separator: a "·" between an Arabic month and a digit is a
  /// neutral character between two runs of opposite direction, and it lands on the wrong side of
  /// the number. Two lines say the same thing and cannot be reordered.
  ///
  /// The count comes from the response rather than being worked out here -- working days come off
  /// the facility's own calendar, and a number this screen invented would disagree with the
  /// balance the card above it shows.
  String _charged(MyLeaveRequest request, AppLocalizations l10n) =>
      request.isHalfDay ? l10n.leaveHalfDay : westernDigits(l10n.leaveDaysCount(request.totalDays.round()));

  (String, StatusTone) _verdict(MyLeaveRequest request, AppLocalizations l10n) {
    if (request.isApproved) return (l10n.leaveStatusApproved, StatusTone.positive);
    if (request.isRejected) return (l10n.leaveStatusRejected, StatusTone.blocked);
    if (request.isPending) return (l10n.leaveStatusPending, StatusTone.warning);
    return (l10n.leaveStatusCancelled, StatusTone.neutral);
  }
}

/// The form. A bottom sheet because it is four fields and a button, and because what it is asked
/// against -- the requests already on the screen behind it -- stays where it was.
class _RequestForm extends ConsumerStatefulWidget {
  const _RequestForm({required this.data});

  final LeaveScreenData data;

  @override
  ConsumerState<_RequestForm> createState() => _RequestFormState();
}

class _RequestFormState extends ConsumerState<_RequestForm> {
  LeaveDraft _draft = const LeaveDraft();
  final _reason = TextEditingController();
  bool _sending = false;
  String? _refusal;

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
    final selected = widget.data.types.where((t) => t.id == _draft.leaveTypeId).firstOrNull;
    final balance = selected == null ? null : widget.data.balanceFor(selected);

    return FormSheet(
      title: l10n.leaveNew,
      children: [
            const SizedBox(height: Gap.lg),
            DropdownButtonFormField<String>(
              initialValue: _draft.leaveTypeId,
              decoration: InputDecoration(
                labelText: l10n.leaveType,
                border: const OutlineInputBorder(),
              ),
              items: [
                for (final type in widget.data.types)
                  DropdownMenuItem(value: type.id, child: Text(type.displayName(language))),
              ],
              onChanged: (id) => setState(() => _draft = _draft.withType(id)),
            ),
            // Shown only once a type is chosen, and only when that type has a balance: an unpaid
            // type has none, and a zero there would read as "you have run out".
            if (balance != null) ...[
              const SizedBox(height: Gap.sm),
              Text(
                westernDigits(
                  '${l10n.leaveBalance}: ${_days(balance.remainingDays)} ${l10n.daysUnit}',
                ),
                style: theme.textTheme.bodySmall?.copyWith(
                  color: theme.colorScheme.onSurfaceVariant,
                ),
              ),
            ],
            const SizedBox(height: Gap.lg),
            OutlinedButton.icon(
              onPressed: _pickDates,
              icon: const Icon(Icons.date_range_outlined),
              label: Text(_dateLabel(language, l10n)),
              style: OutlinedButton.styleFrom(minimumSize: const Size.fromHeight(52)),
            ),
            // A half day is half of one day, which is what the API enforces. Offering the switch
            // on a range would build a request that cannot be sent.
            if (_draft.startDate != null && _draft.startDate == _draft.endDate)
              SwitchListTile(
                contentPadding: EdgeInsets.zero,
                title: Text(l10n.leaveHalfDay),
                value: _draft.isHalfDay,
                onChanged: (value) => setState(() => _draft = _draft.withHalfDay(value)),
              ),
            const SizedBox(height: Gap.md),
            TextField(
              controller: _reason,
              maxLines: 3,
              maxLength: 2000,
              decoration: InputDecoration(
                labelText: l10n.leaveReason,
                border: const OutlineInputBorder(),
              ),
            ),
            if (_refusal != null) ...[
              const SizedBox(height: Gap.xs),
              Text(_refusal!, style: theme.textTheme.bodySmall?.copyWith(color: unavailableInk)),
            ],
            const SizedBox(height: Gap.lg),
            FilledButton(
              onPressed: _draft.isComplete && !_sending ? _submit : null,
              style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(50)),
              child: _sending
                  ? const SizedBox.square(
                      dimension: 18,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : Text(l10n.leaveSubmit),
            ),
         
      ],
    );
  }

  String _dateLabel(String language, AppLocalizations l10n) {
    if (_draft.startDate == null || _draft.endDate == null) return l10n.leavePickDates;

    final format = DateFormat.MMMd(language);
    return westernDigits(
      _draft.startDate == _draft.endDate
          ? format.format(_draft.startDate!)
          : '${format.format(_draft.startDate!)} — ${format.format(_draft.endDate!)}',
    );
  }

  Future<void> _pickDates() async {
    final today = DateTime.now();
    final range = await showDateRangePicker(
      context: context,
      firstDate: DateTime(today.year, today.month, today.day),
      lastDate: DateTime(today.year + 2, today.month, today.day),
    );

    if (range == null) return;
    setState(
      () => _draft = _draft.withDates(
        DateTime(range.start.year, range.start.month, range.start.day),
        DateTime(range.end.year, range.end.month, range.end.day),
      ),
    );
  }

  Future<void> _submit() async {
    final l10n = AppLocalizations.of(context)!;
    setState(() {
      _sending = true;
      _refusal = null;
    });

    try {
      await ref.read(leaveRepositoryProvider).submit(_draft.withReason(_reason.text));
      if (!mounted) return;
      Navigator.of(context).pop(true);
      ScaffoldMessenger.of(context)
        ..clearSnackBars()
        ..showSnackBar(SnackBar(content: Text(l10n.leaveSubmitted)));
    } on DioException catch (error) {
      // Kept on the form rather than thrown at a snackbar: every one of these is something to
      // change about the request that is still on screen.
      if (!mounted) return;
      setState(() {
        _sending = false;
        _refusal = leaveRefusal(error, l10n) ?? l10n.leaveSubmitFailed;
      });
    }
  }

  String _days(double value) =>
      value == value.roundToDouble() ? value.toStringAsFixed(0) : value.toStringAsFixed(1);
}

class _CancelDialog extends StatefulWidget {
  const _CancelDialog({required this.request});

  final MyLeaveRequest request;

  @override
  State<_CancelDialog> createState() => _CancelDialogState();
}

class _CancelDialogState extends State<_CancelDialog> {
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
      title: Text(l10n.leaveCancelTitle),
      content: TextField(
        controller: _controller,
        autofocus: true,
        maxLines: 2,
        decoration: InputDecoration(labelText: l10n.leaveCancelReason),
      ),
      actions: [
        TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(l10n.cancel)),
        FilledButton(
          onPressed: () => Navigator.of(context).pop(_controller.text.trim()),
          child: Text(l10n.leaveCancelTitle),
        ),
      ],
    );
  }
}


