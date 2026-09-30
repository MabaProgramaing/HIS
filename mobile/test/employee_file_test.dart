import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/employee/employee_controller.dart';

void main() {
  Map<String, dynamic> task(String name, {required bool mandatory, required String status, int sequence = 1}) =>
      {
        'id': 'task-$name',
        'taskName': name,
        'isMandatory': mandatory,
        'status': status,
        'sequence': sequence,
      };

  OnboardingCase onboarding({
    required bool allMandatoryComplete,
    String status = 'InProgress',
    List<Map<String, dynamic>> tasks = const [],
  }) =>
      OnboardingCase.fromJson({
        'status': status,
        'allMandatoryTasksComplete': allMandatoryComplete,
        'tasks': tasks,
      });

  EmployeeFile file(OnboardingCase? onboarding, {bool isActive = false}) => EmployeeFile(
        profile: EmployeeProfile.fromJson({
          'id': 'e1',
          'fullName': 'Sara H',
          'employeeNumber': 'EMP-04182',
          'isActive': isActive,
          'employmentStatus': 'PreEmployment',
          'hireDate': '2026-10-01',
        }),
        onboarding: onboarding,
        credentials: const [],
        serviceBreaks: 0,
      );

  group('activationBlocked', () {
    test('is blocked while an open case still has mandatory work', () {
      expect(file(onboarding(allMandatoryComplete: false)).activationBlocked, isTrue);
    });

    test('is not blocked once the mandatory work is done', () {
      expect(file(onboarding(allMandatoryComplete: true)).activationBlocked, isFalse);
    });

    test('is not blocked by a completed case, whatever its flag says', () {
      expect(
        file(onboarding(allMandatoryComplete: false, status: 'Completed')).activationBlocked,
        isFalse,
      );
    });

    test('says nothing about someone who is already active', () {
      // The gate refuses the act of activating. Over an active employee the banner would state a
      // restriction that does not apply and contradict the status chip next to it.
      expect(
        file(onboarding(allMandatoryComplete: false), isActive: true).activationBlocked,
        isFalse,
      );
    });

    test('an employee with no onboarding case at all is not blocked', () {
      // The gate holds back a half-finished onboarding; it does not require one to exist.
      expect(file(null).activationBlocked, isFalse);
    });

    test('follows the server rather than recounting the tasks', () {
      // Deliberately contradictory input: every task looks open, the server says they are not.
      // The screen must not invent a second answer -- the gate that refuses an activation reads
      // this same flag.
      final contradictory = onboarding(
        allMandatoryComplete: true,
        tasks: [task('Safety', mandatory: true, status: 'Pending')],
      );

      expect(file(contradictory).activationBlocked, isFalse);
    });
  });

  group('blockers', () {
    test('names the mandatory tasks that are neither done nor skipped', () {
      final case_ = onboarding(allMandatoryComplete: false, tasks: [
        task('Safety', mandatory: true, status: 'Pending', sequence: 1),
        task('Credential', mandatory: true, status: 'Completed', sequence: 2),
        task('Infection control', mandatory: false, status: 'Pending', sequence: 3),
      ]);

      expect(case_.blockers.map((t) => t.name), ['Safety']);
    });

    test('a skipped mandatory task stops blocking, which is what the gate does too', () {
      final case_ = onboarding(allMandatoryComplete: false, tasks: [
        task('Safety', mandatory: true, status: 'Skipped'),
      ]);

      expect(case_.blockers, isEmpty);
    });

    test('counts completions across every task, mandatory or not', () {
      final case_ = onboarding(allMandatoryComplete: false, tasks: [
        task('a', mandatory: true, status: 'Completed', sequence: 1),
        task('b', mandatory: false, status: 'Completed', sequence: 2),
        task('c', mandatory: true, status: 'Pending', sequence: 3),
      ]);

      expect(case_.completed, 2);
      expect(case_.tasks.length, 3);
    });

    test('keeps tasks in the order the template set, not the order they arrived', () {
      final case_ = onboarding(allMandatoryComplete: false, tasks: [
        task('third', mandatory: false, status: 'Pending', sequence: 3),
        task('first', mandatory: true, status: 'Pending', sequence: 1),
        task('second', mandatory: true, status: 'Pending', sequence: 2),
      ]);

      expect(case_.tasks.map((t) => t.name), ['first', 'second', 'third']);
    });
  });
}
