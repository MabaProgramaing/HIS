import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/overtime/overtime_controller.dart';
import 'package:greenland_hr/features/overtime/overtime_page.dart';
import 'package:greenland_hr/l10n/app_localizations_ar.dart';

void main() {
  group('a request that came back', () {
    Map<String, dynamic> request({
      String type = 'Unplanned',
      String status = 'Pending',
      Object? validated,
    }) =>
        {
          'id': 'ot-1',
          'type': type,
          'overtimeDate': '2026-09-27',
          'requestedHours': 2.5,
          'reason': 'Covered a late admission',
          'status': status,
          'approvalComments': null,
          'validatedActualMinutes': validated,
        };

    test('reads the hours as a fraction, because half an hour is a real claim', () {
      final parsed = MyOvertimeRequest.fromJson(request())!;

      expect(parsed.hours, 2.5);
      expect(parsed.date, DateTime(2026, 9, 27));
      expect(parsed.kind, OvertimeKind.unplanned);
    });

    test('a type this build does not know leaves the row without a label, not without a row', () {
      // The date and the hours are the claim. A label nobody can read is worth less than the
      // request disappearing is costly.
      final parsed = MyOvertimeRequest.fromJson(request(type: 'SomethingNew'))!;

      expect(parsed.kind, isNull);
      expect(parsed.hours, 2.5);
    });

    test('a row with no usable date is dropped', () {
      expect(MyOvertimeRequest.fromJson({'id': 'x', 'overtimeDate': 'not a date'}), isNull);
    });

    test('knows the four states the API can answer with', () {
      expect(MyOvertimeRequest.fromJson(request(status: 'Pending'))!.isPending, isTrue);
      expect(MyOvertimeRequest.fromJson(request(status: 'Approved'))!.isApproved, isTrue);
      expect(MyOvertimeRequest.fromJson(request(status: 'Rejected'))!.isRejected, isTrue);
      expect(MyOvertimeRequest.fromJson(request(status: 'Validated'))!.isValidated, isTrue);
    });

    test('carries what the hours turned out to be, once somebody checked', () {
      expect(MyOvertimeRequest.fromJson(request(validated: 120))!.validatedMinutes, 120);
      expect(MyOvertimeRequest.fromJson(request())!.validatedMinutes, isNull);
    });
  });

  group('the form', () {
    final draft = const OvertimeDraft()
        .withKind(OvertimeKind.unplanned)
        .withDate(DateTime(2026, 9, 27))
        .withHours('2.5');

    test('is not sendable until it has a kind, a day and hours above zero', () {
      expect(const OvertimeDraft().isComplete, isFalse);
      expect(const OvertimeDraft().withKind(OvertimeKind.night).isComplete, isFalse);
      expect(draft.withHours('0').isComplete, isFalse);
      expect(draft.isComplete, isTrue);
    });

    test('an unparseable hours field is nothing, not zero', () {
      // Zero is a number the API refuses; nothing is a field still being typed into.
      expect(draft.withHours('').hours, isNull);
      expect(draft.withHours('.').hours, isNull);
    });

    test('takes a comma as the decimal mark, which is what an Arabic keyboard offers', () {
      expect(draft.withHours('2,5').hours, 2.5);
    });

    test('sends the day in the format the API parses strictly', () {
      expect(draft.toJson()['overtimeDate'], '2026-09-27');
      expect(const OvertimeDraft()
          .withKind(OvertimeKind.night)
          .withDate(DateTime(2026, 1, 5))
          .withHours('1')
          .toJson()['overtimeDate'], '2026-01-05');
    });

    test('sends the type under the name the API knows', () {
      expect(draft.toJson()['type'], 'Unplanned');
      expect(draft.withKind(OvertimeKind.holiday).toJson()['type'], 'Holiday');
    });

    test('an empty reason is sent as nothing, not as an empty string', () {
      expect(draft.withReason('  ').toJson()['reason'], isNull);
      expect(draft.withReason('Late admission').toJson()['reason'], 'Late admission');
    });
  });

  group('showing hours', () {
    test('drops a trailing zero, which reads like a defect on a whole number', () {
      expect(formatHours(2), '2');
      expect(formatHours(2.5), '2.5');
    });
  });

  group('a refusal', () {
    final ar = AppLocalizationsAr();

    DioException refused(String title, {String? detail}) => DioException(
          requestOptions: RequestOptions(path: '/hr/ess/overtime-requests'),
          response: Response<dynamic>(
            requestOptions: RequestOptions(path: '/hr/ess/overtime-requests'),
            statusCode: 409,
            data: {'title': title, 'detail': detail},
          ),
        );

    test('names the one an employee can act on', () {
      expect(overtimeRefusal(refused('OvertimeRequest.DuplicateForDate'), ar), ar.overtimeDuplicate);
    });

    test('falls back to the server\'s own sentence for anything else', () {
      final detail = 'Employee was not found.';

      expect(overtimeRefusal(refused('Employee.NotFound', detail: detail), ar), detail);
    });

    test('is null with nothing readable, so the caller says so itself', () {
      expect(overtimeRefusal(DioException(requestOptions: RequestOptions(path: '/x')), ar), isNull);
    });
  });

  group('the hours on a card', () {
    final ar = AppLocalizationsAr();

    test('carry their unit, because a bare number under a date says nothing', () {
      expect(hoursLabel(2.5, ar), '2.5 ساعة');
    });

    test('are counted the way Arabic counts, not with one plural for everything', () {
      // The reason the count is passed beside the formatted text: these three differ by grammar,
      // not by the digits, and a formatted string cannot be counted.
      expect(hoursLabel(1, ar), 'ساعة واحدة');
      expect(hoursLabel(2, ar), 'ساعتان');
      expect(hoursLabel(3, ar), '3 ساعات');
      expect(hoursLabel(11, ar), '11 ساعة');
    });

    test('a whole number keeps no trailing zero', () {
      expect(hoursLabel(8, ar), isNot(contains('8.0')));
    });
  });
}
