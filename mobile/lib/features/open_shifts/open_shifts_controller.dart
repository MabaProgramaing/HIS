import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/network/api_client.dart';
import '../../l10n/app_localizations.dart';
import '../home/ess_models.dart';
import '../home/ess_repository.dart';

/// A shift on a published roster with nobody's name on it, and whether this employee has already
/// put their hand up for it.
///
/// Claiming does not fill the shift: it raises a Pickup request the manager still decides. So the
/// entry stays open afterwards, and without [claimed] the screen would invite the same person to
/// ask for it again every time they opened it.
class OpenShift {
  const OpenShift({required this.entry, required this.unitName, required this.claimed});

  final RosterEntry entry;
  final String unitName;
  final bool claimed;
}

final openShiftsRepositoryProvider = Provider<OpenShiftsRepository>(
  (ref) => OpenShiftsRepository(ref.watch(apiClientProvider), ref.watch(essRepositoryProvider)),
);

class OpenShiftsRepository {
  OpenShiftsRepository(this._dio, this._ess);

  final Dio _dio;
  final EssRepository _ess;

  /// Across every published period, because "which fortnight is this in" is not a question the
  /// person looking at a corridor noticeboard is asking.
  Future<List<OpenShift>> list() async {
    final periods = (await _ess.rosterPeriods()).where((p) => p.isPublished).toList();
    if (periods.isEmpty) return [];

    final claimedEntryIds = await _claimedEntryIds();

    final perPeriod = await Future.wait(periods.map((period) async {
      final response =
          await _dio.get<dynamic>('/hr/ess/roster/periods/${period.id}/open-shifts');

      return essRows(response.data).map(RosterEntry.fromJson).nonNulls.map(
            (entry) => OpenShift(
              entry: entry,
              unitName: period.orgUnitName,
              claimed: claimedEntryIds.contains(entry.id),
            ),
          );
    }));

    final all = perPeriod.expand((e) => e).toList()
      ..sort((a, b) => a.entry.date.compareTo(b.entry.date));
    return all;
  }

  /// The entries this employee already has a pending claim on. A settled one is not excluded --
  /// a refused claim can be made again, and an approved one is no longer an open shift anyway.
  Future<Set<String>> _claimedEntryIds() async {
    final response = await _dio.get<dynamic>('/hr/ess/shift-swap-requests');

    return essRows(response.data)
        .where((row) => row['status'] == 'Pending')
        .map((row) => '${row['requesterEntryId'] ?? ''}')
        .toSet();
  }

  Future<void> claim(OpenShift shift, String? reason) => _dio.post<dynamic>(
        '/hr/ess/open-shifts/${shift.entry.id}/claim',
        data: {'reason': reason},
      );
}

final openShiftsProvider =
    FutureProvider.autoDispose<List<OpenShift>>((ref) => ref.watch(openShiftsRepositoryProvider).list());

/// Why a claim was refused, where the reason is one the employee can do something about.
///
/// The marketplace checks the same things it checks for a swap -- the 11-hour rest rule, a
/// credential the shift's job requires, a shift already booked that day -- and every one of them
/// is about this person and this shift rather than about the request being malformed.
String? claimRefusal(DioException error, AppLocalizations l10n) {
  final payload = error.response?.data;
  if (payload is! Map) return null;

  return switch ('${payload['title'] ?? ''}') {
    'ShiftSwapRequest.InsufficientRest' => l10n.claimInsufficientRest,
    'ShiftSwapRequest.RequesterDoubleBooked' => l10n.claimAlreadyBooked,
    'ShiftSwapRequest.EntryNotOpen' => l10n.claimNoLongerOpen,
    _ => payload['detail'] as String?,
  };
}
