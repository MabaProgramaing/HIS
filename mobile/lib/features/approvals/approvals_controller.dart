import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../core/network/api_client.dart';
import '../home/ess_models.dart';
import 'approval_models.dart';

final approvalsRepositoryProvider = Provider<ApprovalsRepository>(
  (ref) => ApprovalsRepository(ref.watch(apiClientProvider)),
);

/// The manager's queue, read from the three MSS endpoints that hold one.
///
/// Each list is scoped server-side to "requests from people who report to me", so there is no team
/// id to pass and no way to see somebody else's queue by accident.
class ApprovalsRepository {
  ApprovalsRepository(this._dio);

  final Dio _dio;

  Future<List<PendingApproval>> pending(String languageTag) async {
    final date = DateFormat.MMMd(languageTag);
    String day(dynamic value) => westernDigits(date.format(DateTime.parse('$value'.split('T').first)));

    final (leave, attendance, overtime) = await (
      _dio.get<dynamic>('/hr/mss/approvals/leave'),
      _dio.get<dynamic>('/hr/mss/approvals/attendance-corrections'),
      _dio.get<dynamic>('/hr/mss/approvals/overtime'),
    ).wait;

    return [
      for (final row in essRows(leave.data))
        PendingApproval(
          id: '${row['id']}',
          kind: ApprovalKind.leave,
          employeeName: '${row['employeeName'] ?? ''}',
          headline: '${row['leaveTypeName'] ?? ''}',
          detail: '${day(row['startDate'])} — ${day(row['endDate'])}',
          reason: row['reason'] as String?,
          requestedAt: parseWhen(row['createdAt']),
        ),
      for (final row in essRows(attendance.data))
        PendingApproval(
          id: '${row['id']}',
          kind: ApprovalKind.attendance,
          employeeName: '${row['employeeName'] ?? ''}',
          headline: '${row['adjustmentType'] ?? ''}',
          detail: day(row['attendanceDate']),
          reason: row['reason'] as String?,
          requestedAt: parseWhen(row['createdAt']),
        ),
      for (final row in essRows(overtime.data))
        PendingApproval(
          id: '${row['id']}',
          kind: ApprovalKind.overtime,
          employeeName: '${row['employeeName'] ?? ''}',
          headline: '${row['type'] ?? ''}',
          detail: '${day(row['overtimeDate'])} · ${westernDigits('${row['requestedHours'] ?? ''}')}',
          reason: row['reason'] as String?,
          requestedAt: parseWhen(row['createdAt']),
        ),
    ];
  }

  static const _paths = {
    ApprovalKind.leave: 'leave',
    ApprovalKind.attendance: 'attendance-corrections',
    ApprovalKind.overtime: 'overtime',
  };

  Future<void> approve(PendingApproval approval, String? comments) => _dio.put<dynamic>(
        '/hr/mss/approvals/${_paths[approval.kind]}/${approval.id}/approve',
        data: {'comments': comments},
      );

  /// Leave wants a reason and the other two want a comment, under different field names. Sending
  /// both keeps one call site: the endpoint that does not know a field ignores it, and neither
  /// rejection ends up unexplained.
  Future<void> reject(PendingApproval approval, String reason) => _dio.put<dynamic>(
        '/hr/mss/approvals/${_paths[approval.kind]}/${approval.id}/reject',
        data: {'reason': reason, 'comments': reason},
      );
}

final pendingApprovalsProvider =
    FutureProvider.autoDispose.family<List<PendingApproval>, String>((ref, languageTag) async {
  final list = await ref.watch(approvalsRepositoryProvider).pending(languageTag);
  list.sort((a, b) {
    final left = a.requestedAt, right = b.requestedAt;
    if (left == null || right == null) return 0;
    return left.compareTo(right); // oldest first: the one that has waited longest is the one to look at
  });
  return list;
});
