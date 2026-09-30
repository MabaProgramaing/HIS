import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'ess_models.dart';
import 'ess_repository.dart';

/// Matches CredentialExpiryNotificationJob's LookaheadDays, so the card on the phone and the
/// reminder in the inbox start warning on the same day rather than contradicting each other.
const credentialWarningDays = 30;

/// The next rostered shift, with the unit it belongs to -- which lives on the period, not the entry.
class NextShift {
  const NextShift({required this.entry, required this.unitName});

  final RosterEntry entry;
  final String unitName;
}

/// Everything the home screen draws, assembled once so the screen itself has no fetching in it.
class EssHome {
  const EssHome({
    required this.profile,
    required this.nextShift,
    required this.leave,
    required this.expiringCredential,
    required this.payslipCount,
    required this.preferencesOnFile,
    required this.managesATeam,
    required this.openShiftCount,
  });

  final EssProfile profile;
  final NextShift? nextShift;
  final LeaveBalance? leave;

  /// Only set when something is inside [credentialWarningDays]; the card is a warning, not a list.
  final EmployeeCredential? expiringCredential;
  final int payslipCount;
  final bool preferencesOnFile;
  final bool managesATeam;

  /// Shifts on a published roster with nobody's name on them. The tile appears only when this is
  /// above zero: an empty noticeboard is not worth a row on a screen somebody reads standing up.
  final int openShiftCount;
}

final essHomeProvider = FutureProvider.autoDispose<EssHome>((ref) async {
  final repository = ref.watch(essRepositoryProvider);
  final now = DateTime.now();

  final (profile, periods, balances, credentials, payslips, preferencesOnFile, managesATeam) = await (
    repository.profile(),
    repository.rosterPeriods(),
    repository.leaveBalances(),
    repository.credentials(),
    repository.payslipCount(),
    repository.hasPreferences(),
    repository.managesATeam(),
  ).wait;

  // Read once and shared: an unpublished roster is neither something to turn up for nor something
  // to volunteer for, so both answers come off the same list.
  final published = periods.where((p) => p.isPublished).toList();
  final entriesPerPeriod = await Future.wait(published.map((p) => repository.rosterEntries(p.id)));

  return EssHome(
    profile: profile,
    nextShift: _nextShift(published, entriesPerPeriod, now),
    openShiftCount: await _openShiftCount(repository, published),
    leave: _largestBalance(balances),
    expiringCredential: _soonestExpiring(credentials, now),
    payslipCount: payslips,
    preferencesOnFile: preferencesOnFile,
    managesATeam: managesATeam,
  );
});

/// The soonest shift from today onwards across every published period.
NextShift? _nextShift(
  List<RosterPeriod> published,
  List<List<RosterEntry>> entriesPerPeriod,
  DateTime now,
) {
  final today = DateTime(now.year, now.month, now.day);
  if (published.isEmpty) return null;

  NextShift? soonest;
  for (var i = 0; i < published.length; i++) {
    for (final entry in entriesPerPeriod[i]) {
      if (entry.date.isBefore(today)) continue;
      if (soonest == null || entry.date.isBefore(soonest.entry.date)) {
        soonest = NextShift(entry: entry, unitName: published[i].orgUnitName);
      }
    }
  }
  return soonest;
}

/// Counted rather than listed: the tile says how many and the screen behind it says which.
Future<int> _openShiftCount(EssRepository repository, List<RosterPeriod> published) async {
  if (published.isEmpty) return 0;

  final perPeriod = await Future.wait(published.map((p) => repository.openShifts(p.id)));
  return perPeriod.fold<int>(0, (total, entries) => total + entries.length);
}

/// One number is what the screen has room for, and adding days of different leave types together
/// would be arithmetic on incomparable things -- so it shows the largest balance, named.
LeaveBalance? _largestBalance(List<LeaveBalance> balances) {
  if (balances.isEmpty) return null;
  return balances.reduce((a, b) => b.remainingDays > a.remainingDays ? b : a);
}

EmployeeCredential? _soonestExpiring(List<EmployeeCredential> credentials, DateTime now) {
  EmployeeCredential? soonest;
  for (final credential in credentials) {
    final days = credential.daysUntilExpiry(now);
    if (days == null || days < 0 || days > credentialWarningDays) continue;
    if (soonest == null || days < soonest.daysUntilExpiry(now)!) soonest = credential;
  }
  return soonest;
}

/// Before noon or after, which is as fine a distinction as the two Arabic greetings make.
bool isMorning(DateTime now) => now.hour < 12;
