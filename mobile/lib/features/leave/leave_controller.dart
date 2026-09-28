import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import 'leave_models.dart';

final leaveRepositoryProvider = Provider<LeaveRepository>(
  (ref) => LeaveRepository(ref.watch(apiClientProvider)),
);

/// Everything the leave screen reads and writes. Scoped to the caller server-side like the rest of
/// `hr/ess/*`, so nothing here passes an employee id and nothing can be pointed at somebody else.
class LeaveRepository {
  LeaveRepository(this._dio);

  final Dio _dio;

  Future<List<LeaveType>> types() async {
    final response = await _dio.get<dynamic>('/hr/ess/lookups/leave-types');
    return essRows(response.data).map(LeaveType.fromJson).nonNulls.toList();
  }

  Future<List<MyLeaveRequest>> myRequests() async {
    final response = await _dio.get<dynamic>('/hr/ess/leave-requests');
    final rows = essRows(response.data).map(MyLeaveRequest.fromJson).nonNulls.toList()
      ..sort((a, b) => b.startDate.compareTo(a.startDate));
    return rows;
  }

  Future<List<LeaveBalance>> balances() async {
    final response = await _dio.get<dynamic>('/hr/ess/leave-balances');
    return essRows(response.data).map(LeaveBalance.fromJson).toList();
  }

  Future<void> submit(LeaveDraft draft) =>
      _dio.post<dynamic>('/hr/ess/leave-requests', data: draft.toJson());

  Future<void> cancel(MyLeaveRequest request, String? reason) =>
      _dio.put<dynamic>('/hr/ess/leave-requests/${request.id}/cancel', data: {'reason': reason});
}

/// The catalog, the balances and the requests, read together because the screen is not usable
/// without all three: a type with no balance beside it is a choice made blind.
class LeaveScreenData {
  const LeaveScreenData({required this.types, required this.requests, required this.balances});

  final List<LeaveType> types;
  final List<MyLeaveRequest> requests;
  final List<LeaveBalance> balances;

  /// The request payload carries only the English name, and the catalog beside it carries the
  /// Arabic one. Falls back to what the request said when the type has since left the catalog --
  /// a name somebody recognises beats a blank.
  String nameFor(MyLeaveRequest request, String language) {
    for (final type in types) {
      if (type.id == request.leaveTypeId) return type.displayName(language);
    }
    return request.leaveTypeName;
  }

  /// Null when this type has no balance row, which is ordinary for an unpaid type -- so the form
  /// shows nothing rather than a zero that would read as "you have none left".
  LeaveBalance? balanceFor(LeaveType type) {
    for (final balance in balances) {
      if (balance.leaveTypeId == type.id) return balance;
    }
    return null;
  }
}

final leaveScreenProvider = FutureProvider.autoDispose<LeaveScreenData>((ref) async {
  final repository = ref.watch(leaveRepositoryProvider);

  final (types, requests, balances) = await (
    repository.types(),
    repository.myRequests(),
    repository.balances(),
  ).wait;

  return LeaveScreenData(types: types, requests: requests, balances: balances);
});

/// Turns a refusal into something the employee can act on.
///
/// The codes that carry no server-computed number are translated. The rest -- "at most 5 day(s)
/// per request", "at least 3 month(s) of service" -- keep the server's own sentence, because the
/// number is the actionable part and the payload does not carry it apart from the English. A
/// translated sentence without it would read better and help less.
///
/// Returns null when there is no readable refusal at all, which is the caller's cue to fall back
/// to its own "could not send" wording rather than show an empty line.
String? leaveRefusal(DioException error, AppLocalizations l10n) {
  final payload = error.response?.data;
  if (payload is! Map) return null;

  return switch ('${payload['title'] ?? ''}') {
    'LeaveRequest.NoWorkingDays' => l10n.leaveNoWorkingDays,
    'LeaveRequest.InsufficientBalance' => l10n.leaveInsufficientBalance,
    'LeaveRequest.NoPolicy' => l10n.leaveNoPolicy,
    'LeaveRequest.OnProbation' => l10n.leaveOnProbation,
    'LeaveRequest.CannotCancel' => l10n.leaveCannotCancel,
    'LeaveRequest.PayrollPeriodLocked' => l10n.leavePayrollLocked,
    _ => payload['detail'] as String?,
  };
}
