import 'package:dio/dio.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../core/network/api_client.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import '../overtime/overtime_page.dart';
import 'approval_models.dart';

final approvalsRepositoryProvider = Provider<ApprovalsRepository>(
  (ref) => ApprovalsRepository(ref.watch(apiClientProvider)),
);

/// The manager's queue, read from the four MSS endpoints that hold one.
///
/// Each list is scoped server-side to "requests from people who report to me", so there is no team
/// id to pass and no way to see somebody else's queue by accident.
class ApprovalsRepository {
  ApprovalsRepository(this._dio);

  final Dio _dio;

  Future<List<PendingApproval>> pending(String languageTag, AppLocalizations l10n) async {
    final date = DateFormat.MMMd(languageTag);
    String day(dynamic value) => westernDigits(date.format(DateTime.parse('$value'.split('T').first)));
    String hours(dynamic value) => hoursLabel((value as num?)?.toDouble() ?? 0, l10n);

    final (leave, attendance, overtime, swaps) = await (
      _dio.get<dynamic>('/hr/mss/approvals/leave'),
      _dio.get<dynamic>('/hr/mss/approvals/attendance-corrections'),
      _dio.get<dynamic>('/hr/mss/approvals/overtime'),
      _dio.get<dynamic>('/hr/mss/approvals/shift-swap'),
    ).wait;

    return [
      for (final row in essRows(leave.data)) PendingApproval.leave(row, day, languageTag),
      for (final row in essRows(attendance.data)) PendingApproval.attendance(row, day),
      for (final row in essRows(overtime.data)) PendingApproval.overtime(row, day, hours),
      for (final row in essRows(swaps.data)) PendingApproval.shiftSwap(row, day),
    ];
  }

  static const _paths = {
    ApprovalKind.leave: 'leave',
    ApprovalKind.attendance: 'attendance-corrections',
    ApprovalKind.overtime: 'overtime',
    ApprovalKind.shiftSwap: 'shift-swap',
  };

  Future<void> approve(PendingApproval approval, String? comments) => _dio.put<dynamic>(
        '/hr/mss/approvals/${_paths[approval.kind]}/${approval.id}/approve',
        data: {'comments': comments},
      );

  /// Leave wants a reason and the other three want a comment, under different field names. Sending
  /// both keeps one call site: the endpoint that does not know a field ignores it, and neither
  /// rejection ends up unexplained.
  Future<void> reject(PendingApproval approval, String reason) => _dio.put<dynamic>(
        '/hr/mss/approvals/${_paths[approval.kind]}/${approval.id}/reject',
        data: {'reason': reason, 'comments': reason},
      );
}

final pendingApprovalsProvider =
    FutureProvider.autoDispose.family<List<PendingApproval>, String>((ref, languageTag) async {
  // The queue's wording is keyed on the same language the family already is, so the rows come
  // back worded rather than carrying raw server text for the screen to patch up afterwards.
  final list = await ref
      .watch(approvalsRepositoryProvider)
      .pending(languageTag, lookupAppLocalizations(Locale(languageTag.split('_').first)));
  list.sort((a, b) {
    final left = a.requestedAt, right = b.requestedAt;
    if (left == null || right == null) return 0;
    return left.compareTo(right); // oldest first: the one that has waited longest is the one to look at
  });
  return list;
});
