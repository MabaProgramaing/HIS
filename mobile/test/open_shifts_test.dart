import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/features/home/ess_models.dart';
import 'package:greenland_hr/features/open_shifts/open_shifts_controller.dart';
import 'package:greenland_hr/l10n/app_localizations_ar.dart';

void main() {
  group('an open shift row', () {
    RosterEntry entry() => RosterEntry.fromJson({
          'id': 'entry-1',
          'entryDate': '2026-10-03',
          'shiftName': 'Night 12h',
          'shiftStartTime': '19:00:00',
          'shiftEndTime': '07:00:00',
          'shiftCrossesMidnight': true,
        })!;

    test('carries the entry id, which is what a claim is made against', () {
      expect(entry().id, 'entry-1');
    });

    test('a night shift that wraps past midnight is twelve hours, not minus twelve', () {
      expect(entry().length, const Duration(hours: 12));
    });

    test('an entry with no usable date is dropped rather than shown as today', () {
      expect(RosterEntry.fromJson({'id': 'x', 'entryDate': null}), isNull);
    });

    test('one already claimed is marked, because claiming does not fill it', () {
      // The entry stays unassigned until the manager decides, so without this the same person
      // would be invited to ask for it again every time they opened the screen.
      final claimed = OpenShift(entry: entry(), unitName: 'ICU', claimed: true);
      final free = OpenShift(entry: entry(), unitName: 'ICU', claimed: false);

      expect(claimed.claimed, isTrue);
      expect(free.claimed, isFalse);
    });
  });

  group('a refused claim', () {
    final ar = AppLocalizationsAr();

    DioException refused(String title, {String? detail}) => DioException(
          requestOptions: RequestOptions(path: '/hr/ess/open-shifts/x/claim'),
          response: Response<dynamic>(
            requestOptions: RequestOptions(path: '/hr/ess/open-shifts/x/claim'),
            statusCode: 409,
            data: {'title': title, 'detail': detail},
          ),
        );

    test('names the rule that stopped it, in the reader\'s language', () {
      expect(claimRefusal(refused('ShiftSwapRequest.InsufficientRest'), ar), ar.claimInsufficientRest);
      expect(claimRefusal(refused('ShiftSwapRequest.RequesterDoubleBooked'), ar), ar.claimAlreadyBooked);
      expect(claimRefusal(refused('ShiftSwapRequest.EntryNotOpen'), ar), ar.claimNoLongerOpen);
    });

    test('falls back to the server\'s own sentence for anything else', () {
      final detail = 'The requester does not own the specified roster entry.';

      expect(claimRefusal(refused('ShiftSwapRequest.NotOwner', detail: detail), ar), detail);
    });

    test('is null with nothing readable, so the caller says so itself', () {
      expect(claimRefusal(DioException(requestOptions: RequestOptions(path: '/x')), ar), isNull);
    });
  });
}
