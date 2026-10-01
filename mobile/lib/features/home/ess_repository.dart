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

  /// Entries on a published roster with nobody assigned to them.
  Future<List<RosterEntry>> openShifts(String periodId) async {
    final response = await _dio.get<dynamic>('/hr/ess/roster/periods/$periodId/open-shifts');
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

  /// Whether the employee has ever sent their preferences in. Read from the API's own
  /// `submittedAt` rather than inferred from whether anything is stored: submitting no constraints
  /// at all is a real answer, and inferring could not tell it from never having answered.
  Future<bool> hasPreferences() async {
    final response = await _dio.get<dynamic>('/hr/ess/preferences');
    final json = (response.data as Map).cast<String, dynamic>();
    return json['submittedAt'] != null;
  }

  /// Whether this account manages anyone. MSS resolves a team as "employees whose manager is me",
  /// so an empty answer is the ordinary case for most staff -- the manager card is shown only to
  /// people it would actually do something for.
  ///
  /// A 403 is the other ordinary answer, and the more common one: the baseline `Employee` role
  /// granted on account link holds `hr:ess:access` and not `hr:mss:access`, so every MSS read
  /// refuses outright for anyone who is not also a manager. Letting that refusal through would
  /// fail the whole home screen -- it is assembled from one `.wait` -- which is to say an ordinary
  /// employee could not see a home screen at all.
  Future<bool> managesATeam() async {
    try {
      final response = await _dio.get<dynamic>('/hr/mss/team/roster/periods');
      return essRows(response.data).isNotEmpty;
    } on DioException catch (error) {
      if (error.response?.statusCode == 403) return false;
      rethrow;
    }
  }

  Future<int> payslipCount() async {
    final response = await _dio.get<dynamic>('/hr/ess/payslips');
    return essRows(response.data).length;
  }
}
