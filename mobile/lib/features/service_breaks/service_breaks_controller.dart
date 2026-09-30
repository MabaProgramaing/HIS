import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
import '../home/ess_models.dart';

/// Which continuous-service calculation a break interrupts.
///
/// Only [endOfService] changes a number today. The backend records all four and is explicit that
/// the other three are intent nothing reads yet: "this build does not retrofit every downstream
/// calculator (leave accrual, seniority-based pay, pension) to actually read these flags". The
/// screen says so rather than implying four levers where there is one.
enum BreakEffect { seniority, leave, benefits, endOfService }

const effectsThatBite = {BreakEffect.endOfService};

class TeamMember {
  const TeamMember({required this.id, required this.name, required this.employeeNumber});

  final String id;
  final String name;
  final String employeeNumber;

  factory TeamMember.fromJson(Map<String, dynamic> json) => TeamMember(
        id: '${json['id'] ?? json['employeeId']}',
        name: '${json['fullName'] ?? json['employeeName'] ?? ''}',
        employeeNumber: '${json['employeeNumber'] ?? ''}',
      );
}

class ServiceBreak {
  const ServiceBreak({
    required this.start,
    required this.end,
    required this.reason,
    required this.effects,
  });

  final DateTime start;
  final DateTime? end;
  final String reason;
  final Set<BreakEffect> effects;

  /// Inclusive of both ends: a break from the 1st to the 1st is one day, not zero.
  int? get days => end == null ? null : end!.difference(start).inDays + 1;

  static ServiceBreak? fromJson(Map<String, dynamic> json) {
    final start = DateTime.tryParse('${json['breakStart']}');
    if (start == null) return null;

    return ServiceBreak(
      start: start,
      end: DateTime.tryParse('${json['breakEnd']}'),
      reason: '${json['reason'] ?? ''}',
      effects: {
        if (json['countsAgainstSeniority'] == true) BreakEffect.seniority,
        if (json['countsAgainstLeave'] == true) BreakEffect.leave,
        if (json['countsAgainstBenefits'] == true) BreakEffect.benefits,
        if (json['countsAgainstEndOfService'] == true) BreakEffect.endOfService,
      },
    );
  }
}

final serviceBreaksRepositoryProvider = Provider<ServiceBreaksRepository>(
  (ref) => ServiceBreaksRepository(ref.watch(apiClientProvider)),
);

class ServiceBreaksRepository {
  ServiceBreaksRepository(this._dio);

  final Dio _dio;

  Future<List<TeamMember>> team() async {
    final response = await _dio.get<dynamic>('/hr/mss/team/profile');
    return essRows(response.data).map(TeamMember.fromJson).toList();
  }

  Future<List<ServiceBreak>> forEmployee(String employeeId) async {
    final response =
        await _dio.get<dynamic>('/hr/service-breaks', queryParameters: {'employeeId': employeeId});
    return essRows(response.data).map(ServiceBreak.fromJson).nonNulls.toList();
  }

  Future<void> record({
    required String employeeId,
    required DateTime start,
    required DateTime end,
    required String reason,
    required Set<BreakEffect> effects,
    String? notes,
  }) =>
      _dio.post<dynamic>('/hr/service-breaks', data: {
        'employeeId': employeeId,
        'breakStart': _apiDate(start),
        'breakEnd': _apiDate(end),
        'reason': reason,
        'countsAgainstSeniority': effects.contains(BreakEffect.seniority),
        'countsAgainstLeave': effects.contains(BreakEffect.leave),
        'countsAgainstBenefits': effects.contains(BreakEffect.benefits),
        'countsAgainstEndOfService': effects.contains(BreakEffect.endOfService),
        'notes': notes,
      });
}

String _apiDate(DateTime date) =>
    '${date.year.toString().padLeft(4, '0')}-'
    '${date.month.toString().padLeft(2, '0')}-'
    '${date.day.toString().padLeft(2, '0')}';

final teamProvider =
    FutureProvider.autoDispose<List<TeamMember>>((ref) => ref.watch(serviceBreaksRepositoryProvider).team());

final employeeBreaksProvider = FutureProvider.autoDispose.family<List<ServiceBreak>, String>(
  (ref, employeeId) => ref.watch(serviceBreaksRepositoryProvider).forEmployee(employeeId),
);

/// The combinations the designs name, kept because they are how HR describes a break out loud --
/// "this is a rehire" rather than four separate yes/no answers.
const breakPresets = <String, Set<BreakEffect>>{
  'rehire': {
    BreakEffect.seniority,
    BreakEffect.leave,
    BreakEffect.benefits,
    BreakEffect.endOfService,
  },
  'unpaidLeave': {BreakEffect.benefits, BreakEffect.endOfService},
  'secondment': {BreakEffect.leave},
};
