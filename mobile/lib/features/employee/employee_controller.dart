import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
import '../home/ess_models.dart';

/// One onboarding task, as the case holds it.
class OnboardingTask {
  const OnboardingTask({
    required this.id,
    required this.name,
    required this.isMandatory,
    required this.status,
    required this.sequence,
  });

  final String id;
  final String name;
  final bool isMandatory;
  final String status;
  final int sequence;

  bool get isDone => status == 'Completed';
  bool get isSkipped => status == 'Skipped';

  /// What actually holds the gate shut: a mandatory task that is neither done nor skipped.
  bool get blocksActivation => isMandatory && !isDone && !isSkipped;

  static OnboardingTask? fromJson(Map<String, dynamic> json) {
    final id = json['id'] as String?;
    if (id == null) return null;
    return OnboardingTask(
      id: id,
      name: '${json['taskName'] ?? ''}',
      isMandatory: json['isMandatory'] == true,
      status: '${json['status'] ?? ''}',
      sequence: (json['sequence'] as num?)?.toInt() ?? 0,
    );
  }
}

class OnboardingCase {
  const OnboardingCase({
    required this.status,
    required this.allMandatoryComplete,
    required this.tasks,
  });

  final String status;

  /// The server's own answer, not one worked out here from the task list. The gate that refuses an
  /// activation reads this; second-guessing it on the phone would mean two answers to one question.
  final bool allMandatoryComplete;

  final List<OnboardingTask> tasks;

  int get completed => tasks.where((t) => t.isDone).length;
  List<OnboardingTask> get blockers => tasks.where((t) => t.blocksActivation).toList();

  factory OnboardingCase.fromJson(Map<String, dynamic> json) {
    final tasks = essRows(json['tasks']).map(OnboardingTask.fromJson).nonNulls.toList()
      ..sort((a, b) => a.sequence.compareTo(b.sequence));

    return OnboardingCase(
      status: '${json['status'] ?? ''}',
      allMandatoryComplete: json['allMandatoryTasksComplete'] == true,
      tasks: tasks,
    );
  }
}

class EmployeeProfile {
  const EmployeeProfile({
    required this.id,
    required this.name,
    required this.employeeNumber,
    required this.isActive,
    required this.employmentStatus,
    required this.hireDate,
  });

  final String id;
  final String name;
  final String employeeNumber;
  final bool isActive;
  final String employmentStatus;
  final DateTime? hireDate;

  factory EmployeeProfile.fromJson(Map<String, dynamic> json) => EmployeeProfile(
        id: '${json['id']}',
        name: '${json['fullName'] ?? json['employeeName'] ?? ''}',
        employeeNumber: '${json['employeeNumber'] ?? ''}',
        isActive: json['isActive'] == true,
        employmentStatus: '${json['employmentStatus'] ?? ''}',
        hireDate: DateTime.tryParse('${json['hireDate']}'),
      );
}

/// Everything the profile screen draws for one person.
class EmployeeFile {
  const EmployeeFile({
    required this.profile,
    required this.onboarding,
    required this.credentials,
    required this.serviceBreaks,
  });

  final EmployeeProfile profile;
  final OnboardingCase? onboarding;
  final List<EmployeeCredential> credentials;
  final int serviceBreaks;

  /// Blocked when there is an open case whose mandatory work is not finished. An employee with no
  /// case at all is not blocked -- the gate exists to hold back a half-finished onboarding, not to
  /// require one.
  ///
  /// Only ever says so about someone waiting to be activated. The gate refuses the act of
  /// activating; showing "activation blocked" over an employee who is already active states a
  /// restriction that does not apply to them and reads as a contradiction of the chip beside it.
  bool get activationBlocked =>
      !profile.isActive &&
      onboarding != null &&
      onboarding!.status != 'Completed' &&
      !onboarding!.allMandatoryComplete;
}

final employeeFileRepositoryProvider = Provider<EmployeeFileRepository>(
  (ref) => EmployeeFileRepository(ref.watch(apiClientProvider)),
);

class EmployeeFileRepository {
  EmployeeFileRepository(this._dio);

  final Dio _dio;

  Future<List<EmployeeProfile>> team() async {
    final response = await _dio.get<dynamic>('/hr/mss/team/profile');
    return essRows(response.data).map(EmployeeProfile.fromJson).toList();
  }

  Future<EmployeeFile> file(EmployeeProfile profile) async {
    final (cases, credentials, breaks) = await (
      _dio.get<dynamic>('/hr/onboarding', queryParameters: {'employeeId': profile.id}),
      _dio.get<dynamic>('/hr/credentials', queryParameters: {'employeeId': profile.id}),
      _dio.get<dynamic>('/hr/service-breaks', queryParameters: {'employeeId': profile.id}),
    ).wait;

    final caseSummary = essRows(cases.data).firstOrNull;
    OnboardingCase? onboarding;
    if (caseSummary != null) {
      // The list gives counts; the tasks themselves and the gate's own answer are on the detail.
      final detail = await _dio.get<dynamic>('/hr/onboarding/${caseSummary['id']}');
      onboarding = OnboardingCase.fromJson((detail.data as Map).cast<String, dynamic>());
    }

    return EmployeeFile(
      profile: profile,
      onboarding: onboarding,
      credentials: essRows(credentials.data).map(EmployeeCredential.fromJson).nonNulls.toList(),
      serviceBreaks: essRows(breaks.data).length,
    );
  }
}

final employeeTeamProvider =
    FutureProvider.autoDispose<List<EmployeeProfile>>((ref) => ref.watch(employeeFileRepositoryProvider).team());

final employeeFileProvider = FutureProvider.autoDispose.family<EmployeeFile, EmployeeProfile>(
  (ref, profile) => ref.watch(employeeFileRepositoryProvider).file(profile),
);
