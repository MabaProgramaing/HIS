import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
import 'ess_models.dart';

final essRepositoryProvider = Provider<EssRepository>(
  (ref) => EssRepository(ref.watch(apiClientProvider)),
);

/// The self-service reads the home screen is built from.
///
/// Everything here is scoped to the caller server-side -- `hr/ess/*` resolves "which employee is
/// this?" from the token and never takes an employee id -- so there is no identifier to pass and
/// none to get wrong.
class EssRepository {
  EssRepository(this._dio);

  final Dio _dio;

  Future<EssProfile> profile() async {
    final response = await _dio.get<dynamic>('/hr/ess/profile');
    return EssProfile.fromJson((response.data as Map).cast<String, dynamic>());
  }

  Future<List<RosterPeriod>> rosterPeriods() async {
    final response = await _dio.get<dynamic>('/hr/ess/roster/periods');
    return essRows(response.data).map(RosterPeriod.fromJson).toList();
  }

  Future<List<RosterEntry>> rosterEntries(String periodId) async {
    final response = await _dio.get<dynamic>('/hr/ess/roster/periods/$periodId/entries');
    return essRows(response.data).map(RosterEntry.fromJson).nonNulls.toList();
  }

  Future<List<LeaveBalance>> leaveBalances() async {
    final response = await _dio.get<dynamic>('/hr/ess/leave-balances');
    return essRows(response.data).map(LeaveBalance.fromJson).toList();
  }

  Future<List<EmployeeCredential>> credentials() async {
    final response = await _dio.get<dynamic>('/hr/ess/credentials');
    return essRows(response.data).map(EmployeeCredential.fromJson).nonNulls.toList();
  }

  Future<int> payslipCount() async {
    final response = await _dio.get<dynamic>('/hr/ess/payslips');
    return essRows(response.data).length;
  }
}
