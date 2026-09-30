import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/home/ess_models.dart';
import 'package:greenland_hr/features/leave/leave_controller.dart';
import 'package:greenland_hr/features/leave/leave_models.dart';
import 'package:greenland_hr/l10n/app_localizations_ar.dart';

void main() {
  group('the leave type catalog', () {
    Map<String, dynamic> type({bool active = true, String? arabic = 'إجازة سنوية'}) => {
          'id': 'type-1',
          'code': 'ANNUAL',
          'name': 'Annual Leave',
          'arabicName': arabic,
          'isPaid': true,
          'isActive': active,
        };

    test('a deactivated type is not a choice', () {
      // It is still in the catalog because the requests already filed against it have to keep
      // naming something. Offering it would only produce a request the server refuses.
      expect(LeaveType.fromJson(type(active: false)), isNull);
    });

    test('shows the Arabic name to an Arabic reader and the English one otherwise', () {
      final parsed = LeaveType.fromJson(type())!;

      expect(parsed.displayName('ar'), 'إجازة سنوية');
      expect(parsed.displayName('en'), 'Annual Leave');
    });

    test('falls back to the English name when no Arabic one was entered', () {
      expect(LeaveType.fromJson(type(arabic: null))!.displayName('ar'), 'Annual Leave');
      expect(LeaveType.fromJson(type(arabic: ''))!.displayName('ar'), 'Annual Leave');
    });
  });

  group('a request that came back', () {
    Map<String, dynamic> request({
      String status = 'Pending',
      String start = '2026-10-12',
      String end = '2026-10-16',
    }) =>
        {
          'id': 'req-1',
          'leaveTypeId': 'type-1',
          'leaveTypeName': 'Annual Leave',
          'startDate': start,
          'endDate': end,
          'totalDays': 3,
          'isHalfDay': false,
          'reason': 'Family',
          'status': status,
          'rejectionReason': null,
          'createdAt': '2026-10-01T09:00:00+00:00',
        };

    test('keeps the days the server charged, not the days on the calendar', () {
      // 12 to 16 October is five calendar days and three working ones. The phone does not know
      // the facility's holidays, so it shows what came back rather than what it could count.
      final parsed = MyLeaveRequest.fromJson(request())!;

      expect(parsed.totalDays, 3);
      expect(parsed.startDate, DateTime(2026, 10, 12));
      expect(parsed.endDate, DateTime(2026, 10, 16));
    });

    test('a row with no usable dates is dropped rather than rendered as today', () {
      expect(MyLeaveRequest.fromJson(request(start: 'not a date')), isNull);
    });

    group('cancelling', () {
      final today = DateTime(2026, 10, 10);

      test('is offered while nobody has decided', () {
        expect(MyLeaveRequest.fromJson(request())!.canCancel(today), isTrue);
        expect(MyLeaveRequest.fromJson(request(status: 'Draft'))!.canCancel(today), isTrue);
      });

      test('is still offered on an approved request that has not started', () {
        expect(MyLeaveRequest.fromJson(request(status: 'Approved'))!.canCancel(today), isTrue);
      });

      test('is not offered once an approved leave has begun', () {
        final started = request(status: 'Approved', start: '2026-10-09', end: '2026-10-16');

        expect(MyLeaveRequest.fromJson(started)!.canCancel(today), isFalse);
      });

      test('is not offered on the first day itself', () {
        final startsToday = request(status: 'Approved', start: '2026-10-10', end: '2026-10-16');

        expect(MyLeaveRequest.fromJson(startsToday)!.canCancel(today), isFalse);
      });

      test('is not offered on one already settled', () {
        expect(MyLeaveRequest.fromJson(request(status: 'Rejected'))!.canCancel(today), isFalse);
        expect(MyLeaveRequest.fromJson(request(status: 'Cancelled'))!.canCancel(today), isFalse);
      });
    });
  });

  group('the form', () {
    final draft = const LeaveDraft()
        .withType('type-1')
        .withDates(DateTime(2026, 10, 12), DateTime(2026, 10, 16));

    test('is not sendable until it has a type and a span', () {
      expect(const LeaveDraft().isComplete, isFalse);
      expect(const LeaveDraft().withType('type-1').isComplete, isFalse);
      expect(draft.isComplete, isTrue);
    });

    test('sends the dates in the format the API parses strictly', () {
      expect(draft.toJson()['startDate'], '2026-10-12');
      expect(draft.toJson()['endDate'], '2026-10-16');
    });

    test('pads single digits', () {
      final january = const LeaveDraft()
          .withType('t')
          .withDates(DateTime(2026, 1, 5), DateTime(2026, 1, 5));

      expect(january.toJson()['startDate'], '2026-01-05');
    });

    test('an empty reason is sent as nothing, not as an empty string', () {
      expect(draft.withReason('   ').toJson()['reason'], isNull);
      expect(draft.withReason('Family').toJson()['reason'], 'Family');
    });

    group('half a day', () {
      test('is half of one day, so choosing it collapses the span', () {
        final half = draft.withHalfDay(true);

        expect(half.isHalfDay, isTrue);
        expect(half.endDate, half.startDate);
      });

      test('turns itself off when a span is picked afterwards', () {
        // The API refuses a half day across a range outright. Letting the switch survive the date
        // picker would build a request that cannot be sent and say nothing about why.
        final widened = draft.withHalfDay(true).withDates(DateTime(2026, 10, 12), DateTime(2026, 10, 16));

        expect(widened.isHalfDay, isFalse);
      });

      test('survives a span of exactly one day', () {
        final sameDay = draft.withDates(DateTime(2026, 10, 12), DateTime(2026, 10, 12)).withHalfDay(true);

        expect(sameDay.withDates(DateTime(2026, 10, 12), DateTime(2026, 10, 12)).isHalfDay, isTrue);
      });
    });
  });

  group('naming a request', () {
    LeaveType type(String id, String name, String? arabic) => LeaveType.fromJson(
        {'id': id, 'name': name, 'arabicName': arabic, 'isPaid': true, 'isActive': true})!;

    MyLeaveRequest request(String typeId) => MyLeaveRequest.fromJson({
          'id': 'r',
          'leaveTypeId': typeId,
          'leaveTypeName': 'Annual Leave',
          'startDate': '2026-10-12',
          'endDate': '2026-10-12',
          'totalDays': 1,
          'status': 'Pending',
        })!;

    test('uses the catalog, so the list says what the picker said', () {
      // The request payload only knows the English name. Showing it would mean asking in Arabic
      // and being answered in English, on the same screen.
      final data = LeaveScreenData(
        types: [type('type-1', 'Annual Leave', 'إجازة سنوية')],
        requests: const [],
        balances: const [],
      );

      expect(data.nameFor(request('type-1'), 'ar'), 'إجازة سنوية');
      expect(data.nameFor(request('type-1'), 'en'), 'Annual Leave');
    });

    test('falls back to the name on the request when the type has left the catalog', () {
      const data = LeaveScreenData(types: [], requests: [], balances: []);

      expect(data.nameFor(request('type-gone'), 'ar'), 'Annual Leave');
    });
  });

  group('matching a balance to a type', () {
    LeaveBalance balance(String id) =>
        LeaveBalance.fromJson({'leaveTypeId': id, 'leaveTypeName': 'Annual Leave', 'remainingBalance': 21});

    LeaveType type(String id, String name) =>
        LeaveType.fromJson({'id': id, 'name': name, 'arabicName': null, 'isPaid': true, 'isActive': true})!;

    test('is by identity, so two types with one name do not swap balances', () {
      final data = LeaveScreenData(
        types: [type('type-1', 'Annual Leave'), type('type-2', 'Annual Leave')],
        requests: const [],
        balances: [balance('type-2')],
      );

      expect(data.balanceFor(type('type-1', 'Annual Leave')), isNull);
      expect(data.balanceFor(type('type-2', 'Annual Leave'))?.remainingDays, 21);
    });

    test('an unpaid type with no balance row reads as absent, not as zero', () {
      // Zero would say "you have run out". Nothing says "this type is not counted in days".
      final data = LeaveScreenData(types: const [], requests: const [], balances: [balance('type-1')]);

      expect(data.balanceFor(type('type-9', 'Unpaid Leave')), isNull);
    });
  });

  group('a refusal', () {
    final ar = AppLocalizationsAr();

    DioException refused(String title, {String? detail}) => DioException(
          requestOptions: RequestOptions(path: '/hr/ess/leave-requests'),
          response: Response<dynamic>(
            requestOptions: RequestOptions(path: '/hr/ess/leave-requests'),
            statusCode: 409,
            data: {'title': title, 'detail': detail},
          ),
        );

    test('is said in the reader\'s language when it carries no number', () {
      expect(leaveRefusal(refused('LeaveRequest.InsufficientBalance'), ar), ar.leaveInsufficientBalance);
      expect(leaveRefusal(refused('LeaveRequest.NoWorkingDays'), ar), ar.leaveNoWorkingDays);
      expect(leaveRefusal(refused('LeaveRequest.OnProbation'), ar), ar.leaveOnProbation);
    });

    test('keeps the server\'s sentence when the number is the actionable part', () {
      // "at most 5 day(s)" translated without the 5 would read better and help less.
      final detail = 'This leave type allows at most 5 day(s) per request.';

      expect(leaveRefusal(refused('LeaveRequest.AboveMaximum', detail: detail), ar), detail);
    });

    test('is null when there is nothing readable, so the caller can say so itself', () {
      expect(leaveRefusal(refused('LeaveRequest.AboveMaximum'), ar), isNull);
      expect(
        leaveRefusal(
          DioException(requestOptions: RequestOptions(path: '/x')),
          ar,
        ),
        isNull,
      );
    });
  });
}
