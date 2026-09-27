import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
import '../home/ess_models.dart';

/// Spec §163. A pool is a group of staff who can cover departments other than their own, and the
/// question worth asking of it is not "who is in it" but "who can actually go there today" --
/// which the API answers per department against real competency and credential records.
class StaffingPool {
  const StaffingPool({
    required this.id,
    required this.name,
    required this.isActive,
    required this.memberCount,
    required this.departments,
  });

  final String id;
  final String name;
  final bool isActive;
  final int memberCount;
  final List<PoolDepartment> departments;

  factory StaffingPool.fromDetail(Map<String, dynamic> json) => StaffingPool(
        id: '${json['id']}',
        name: '${json['name'] ?? ''}',
        isActive: json['isActive'] == true,
        memberCount: essRows(json['members']).where((m) => m['isActive'] != false).length,
        departments: essRows(json['eligibleDepartments'])
            .map((d) => PoolDepartment(id: '${d['orgUnitId']}', name: '${d['orgUnitName'] ?? ''}'))
            .toList(),
      );
}

class PoolDepartment {
  const PoolDepartment({required this.id, required this.name});

  final String id;
  final String name;
}

class EligibilityMember {
  const EligibilityMember({
    required this.employeeName,
    required this.isEligible,
    required this.gapReasons,
  });

  final String employeeName;
  final bool isEligible;

  /// One entry per competency or credential the member is short of. Empty when they are eligible.
  final List<String> gapReasons;

  factory EligibilityMember.fromJson(Map<String, dynamic> json) => EligibilityMember(
        employeeName: '${json['employeeName'] ?? ''}',
        isEligible: json['isEligible'] == true,
        gapReasons:
            (json['gapReasons'] as List<dynamic>? ?? const []).map((r) => '$r').toList(),
      );
}

class DepartmentEligibility {
  const DepartmentEligibility({required this.departmentName, required this.members});

  final String departmentName;
  final List<EligibilityMember> members;

  int get passing => members.where((m) => m.isEligible).length;
}

final poolsRepositoryProvider = Provider<PoolsRepository>(
  (ref) => PoolsRepository(ref.watch(apiClientProvider)),
);

class PoolsRepository {
  PoolsRepository(this._dio);

  final Dio _dio;

  /// The first active pool, read in detail. A facility can hold several; the phone shows the one
  /// a floating nurse would be asked about rather than making someone pick from a list they have
  /// no way to tell apart on a small screen.
  Future<StaffingPool?> activePool() async {
    final list = await _dio.get<dynamic>('/hr/staffing-pools', queryParameters: {'isActive': true});
    final first = essRows(list.data).firstOrNull;
    if (first == null) return null;

    final detail = await _dio.get<dynamic>('/hr/staffing-pools/${first['id']}');
    return StaffingPool.fromDetail((detail.data as Map).cast<String, dynamic>());
  }

  Future<DepartmentEligibility> eligibility(String poolId, String orgUnitId) async {
    final response =
        await _dio.get<dynamic>('/hr/staffing-pools/$poolId/eligible-for-department/$orgUnitId');
    final json = (response.data as Map).cast<String, dynamic>();

    return DepartmentEligibility(
      departmentName: '${json['orgUnitName'] ?? ''}',
      members: essRows(json['members']).map(EligibilityMember.fromJson).toList(),
    );
  }
}

final activePoolProvider =
    FutureProvider.autoDispose<StaffingPool?>((ref) => ref.watch(poolsRepositoryProvider).activePool());

/// Keyed by pool and department so switching between departments re-runs the check rather than
/// showing a stale answer -- the whole point of the screen is that the answer changes.
final eligibilityProvider = FutureProvider.autoDispose
    .family<DepartmentEligibility, ({String poolId, String orgUnitId})>(
  (ref, key) => ref.watch(poolsRepositoryProvider).eligibility(key.poolId, key.orgUnitId),
);
