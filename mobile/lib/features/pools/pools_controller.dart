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

/// Which kind of requirement a gap or a warning is about. The two are worded differently and lapse
/// differently -- a credential costs the member every department that asks for it, a competency
/// only this one -- so the screen has to know which it is holding.
enum RequirementKind {
  competency,
  credential;

  static RequirementKind? parse(String? value) => switch (value?.toLowerCase()) {
        'competency' => RequirementKind.competency,
        'credential' => RequirementKind.credential,
        _ => null,
      };
}

/// A requirement the member does not satisfy at all -- never held, or held and lapsed.
///
/// Carries the kind and the requirement's name rather than a finished sentence, so the screen can
/// say it in the reader's language the same way it says a warning.
class EligibilityGap {
  const EligibilityGap({required this.kind, required this.requirement});

  final RequirementKind kind;
  final String requirement;

  static EligibilityGap? fromJson(Map<String, dynamic> json) {
    final kind = RequirementKind.parse(json['kind'] as String?);
    if (kind == null) return null;

    return EligibilityGap(kind: kind, requirement: '${json['requirement'] ?? ''}');
  }
}

/// A requirement the member holds today and loses within the month.
///
/// The API sends the days left rather than a sentence, so the count goes through Arabic's own
/// plural rules here instead of arriving pre-worded in English.
class EligibilityWarning {
  const EligibilityWarning({
    required this.kind,
    required this.requirement,
    required this.daysRemaining,
  });

  final RequirementKind kind;
  final String requirement;

  /// 0 means it lapses tonight. Never negative: anything already expired is a gap, not a warning.
  final int daysRemaining;

  /// Null when the payload names a kind this build does not know, which is dropped rather than
  /// guessed -- showing the wrong consequence is worse than showing none.
  static EligibilityWarning? fromJson(Map<String, dynamic> json) {
    final kind = RequirementKind.parse(json['kind'] as String?);
    final days = json['daysRemaining'];
    if (kind == null || days is! int) return null;

    return EligibilityWarning(
      kind: kind,
      requirement: '${json['requirement'] ?? ''}',
      daysRemaining: days,
    );
  }
}

class EligibilityMember {
  const EligibilityMember({
    required this.employeeName,
    required this.isEligible,
    required this.gaps,
    required this.warnings,
  });

  final String employeeName;
  final bool isEligible;

  /// One entry per competency or credential the member is short of. Empty when they are eligible.
  final List<EligibilityGap> gaps;

  /// One entry per requirement they still hold but lose soon. Independent of [isEligible]: they
  /// can cover the shift today, which is why this is a warning and not a gap.
  final List<EligibilityWarning> warnings;

  /// Eligible today, and not for much longer. Split out from [isEligible] because a planner
  /// filling next month's roster needs the two apart, while today's charge nurse does not.
  bool get isWarned => isEligible && warnings.isNotEmpty;

  factory EligibilityMember.fromJson(Map<String, dynamic> json) => EligibilityMember(
        employeeName: '${json['employeeName'] ?? ''}',
        isEligible: json['isEligible'] == true,
        gaps: essRows(json['gaps']).map(EligibilityGap.fromJson).nonNulls.toList(),
        warnings: essRows(json['warnings']).map(EligibilityWarning.fromJson).nonNulls.toList(),
      );
}

class DepartmentEligibility {
  const DepartmentEligibility({required this.departmentName, required this.members});

  final String departmentName;
  final List<EligibilityMember> members;

  int get passing => members.where((m) => m.isEligible).length;

  /// Counted separately from [passing]: a warned member still passes today, so folding them in
  /// with the blocked would understate cover, and out of the count would overstate the problem.
  int get warned => members.where((m) => m.isWarned).length;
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
