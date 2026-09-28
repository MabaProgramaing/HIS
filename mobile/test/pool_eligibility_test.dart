import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/pools/pools_controller.dart';
import 'package:greenland_hr/l10n/app_localizations_ar.dart';
import 'package:greenland_hr/l10n/app_localizations_en.dart';

void main() {
  Map<String, dynamic> member({
    bool eligible = true,
    List<dynamic> gaps = const [],
    List<dynamic> warnings = const [],
  }) =>
      {
        'employeeName': 'Noura Khalid',
        'isEligible': eligible,
        'gaps': gaps,
        'warnings': warnings,
      };

  Map<String, dynamic> gap({String kind = 'Competency', String requirement = 'Emergency Triage'}) =>
      {'kind': kind, 'requirement': requirement};

  Map<String, dynamic> warning({
    String kind = 'Credential',
    String requirement = 'ProfessionalLicense',
    Object? days = 12,
  }) =>
      {'kind': kind, 'requirement': requirement, 'daysRemaining': days};

  group('parsing a warning', () {
    test('reads the kind the API sends as an enum name', () {
      final parsed = EligibilityWarning.fromJson(warning())!;

      expect(parsed.kind, RequirementKind.credential);
      expect(parsed.requirement, 'ProfessionalLicense');
      expect(parsed.daysRemaining, 12);
    });

    test('a competency is told apart from a credential, because the consequence differs', () {
      expect(
        EligibilityWarning.fromJson(warning(kind: 'Competency'))!.kind,
        RequirementKind.competency,
      );
    });

    test('a kind this build does not know is dropped rather than guessed', () {
      expect(EligibilityWarning.fromJson(warning(kind: 'WorkAuthorization')), isNull);
    });

    test('a missing day count is dropped rather than shown as zero days left', () {
      // Zero would read as "expires tonight" -- the most alarming thing the screen can say, from
      // the least trustworthy payload.
      expect(EligibilityWarning.fromJson(warning(days: null)), isNull);
      expect(EligibilityWarning.fromJson(warning(days: 'soon')), isNull);
    });
  });

  group('a member who is eligible and about to stop', () {
    test('is warned, not blocked', () {
      final parsed = EligibilityMember.fromJson(member(warnings: [warning()]));

      expect(parsed.isEligible, isTrue);
      expect(parsed.isWarned, isTrue);
      expect(parsed.warnings, hasLength(1));
    });

    test('an eligible member with nothing lapsing is not warned', () {
      expect(EligibilityMember.fromJson(member()).isWarned, isFalse);
    });

    test('a blocked member is blocked even when they carry warnings', () {
      // They hold a licence expiring in a fortnight and are missing a competency outright. The
      // card has to read "not eligible" -- the amber state would say they can cover the shift.
      final parsed = EligibilityMember.fromJson(
        member(eligible: false, gaps: [gap()], warnings: [warning()]),
      );

      expect(parsed.isWarned, isFalse);
      expect(parsed.gaps, hasLength(1));
      expect(parsed.warnings, hasLength(1));
    });

    test('an older response with no warnings field parses as none', () {
      final parsed = EligibilityMember.fromJson({
        'employeeName': 'Noura Khalid',
        'isEligible': true,
        'gaps': <dynamic>[],
      });

      expect(parsed.warnings, isEmpty);
      expect(parsed.isWarned, isFalse);
    });
  });

  group('counting a department', () {
    DepartmentEligibility of(List<Map<String, dynamic>> members) => DepartmentEligibility(
          departmentName: 'ICU',
          members: members.map(EligibilityMember.fromJson).toList(),
        );

    test('a warned member still counts as passing', () {
      final icu = of([member(warnings: [warning()]), member()]);

      expect(icu.passing, 2);
      expect(icu.warned, 1);
    });

    test('a blocked member counts in neither', () {
      final icu = of([member(eligible: false, gaps: [gap(kind: 'Credential', requirement: 'Bls')])]);

      expect(icu.passing, 0);
      expect(icu.warned, 0);
    });
  });

  group('parsing a gap', () {
    test('carries the kind and the name, so the screen can word it itself', () {
      final parsed = EligibilityGap.fromJson(gap())!;

      expect(parsed.kind, RequirementKind.competency);
      expect(parsed.requirement, 'Emergency Triage');
    });

    test('a kind this build does not know is dropped', () {
      expect(EligibilityGap.fromJson(gap(kind: 'WorkAuthorization')), isNull);
    });
  });

  group('the Arabic sentence', () {
    final ar = AppLocalizationsAr();

    test('names the day count through Arabic plural rules, not a bare number', () {
      expect(ar.poolWarningCredential('الترخيص', 12), contains('بعد 12 يوماً'));
      expect(ar.poolWarningCredential('الترخيص', 5), contains('بعد 5 أيام'));
      expect(ar.poolWarningCredential('الترخيص', 2), contains('بعد يومين'));
      expect(ar.poolWarningCredential('الترخيص', 1), contains('غداً'));
    });

    test('says "today" rather than "in 0 days" for one lapsing tonight', () {
      expect(ar.poolWarningCredential('الترخيص', 0), contains('اليوم'));
      expect(ar.poolWarningCredential('الترخيص', 0), isNot(contains('0')));
    });

    test('digits stay Western, matching every other number in the app', () {
      expect(ar.poolWarningCompetency('الفرز', 12), contains('12'));
    });

    test('a credential costs every department and a competency only this one', () {
      expect(ar.poolWarningCredential('الترخيص', 12), contains('كل قسم'));
      expect(ar.poolWarningCompetency('الفرز', 12), contains('هذا القسم'));
    });

    test('a gap agrees with the noun it is about, which is why the two differ', () {
      expect(ar.poolGapCredential('الترخيص المهني'), contains('مفقود أو منتهي'));
      expect(ar.poolGapCompetency('الفرز'), contains('مفقودة أو منتهية'));
    });
  });

  group('the English sentence', () {
    final en = AppLocalizationsEn();

    test('reads as a sentence for the counts a month can hold', () {
      expect(en.poolWarningCredential('Licence', 12), startsWith('Licence expires in 12 days'));
      expect(en.poolWarningCredential('Licence', 1), contains('tomorrow'));
      expect(en.poolWarningCredential('Licence', 0), contains('today'));
    });
  });
}
