import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../core/auth/auth_controller.dart';
import '../features/home/ess_repository.dart';
import '../l10n/app_localizations.dart';

/// Whether this account manages anyone, cached rather than asked per screen: the answer decides
/// what the navigation bar contains and cannot change while one person is signed in.
///
/// It can change when a different person signs in, which is why the session is watched. Without
/// that the answer outlives the account it was about: sign out of an employee's app, sign into a
/// manager's, and the manager gets the employee's navigation -- no bar at all.
final managesATeamProvider = FutureProvider<bool>((ref) {
  ref.watch(authControllerProvider);
  return ref.watch(essRepositoryProvider).managesATeam();
});

class _Destination {
  const _Destination(this.route, this.icon, this.selectedIcon, this.label);

  final String route;
  final IconData icon;
  final IconData selectedIcon;
  final String Function(AppLocalizations) label;
}

const _employeeDestinations = [
  _Destination('/', Icons.home_outlined, Icons.home, _homeLabel),
  _Destination('/preferences', Icons.event_available_outlined, Icons.event_available, _prefsLabel),
];

const _managerDestinations = [
  ..._employeeDestinations,
  _Destination('/approvals', Icons.fact_check_outlined, Icons.fact_check, _approvalsLabel),
  _Destination('/attendance', Icons.schedule_outlined, Icons.schedule, _attendanceLabel),
  _Destination('/team-preferences', Icons.groups_outlined, Icons.groups, _teamLabel),
];

String _homeLabel(AppLocalizations l10n) => l10n.navHome;
String _prefsLabel(AppLocalizations l10n) => l10n.navPreferences;
String _approvalsLabel(AppLocalizations l10n) => l10n.navApprovals;
String _teamLabel(AppLocalizations l10n) => l10n.navTeam;
String _attendanceLabel(AppLocalizations l10n) => l10n.navAttendance;

/// The bar every top-level screen hands to its Scaffold.
///
/// It draws nothing until there are at least three places to go. Someone with no direct reports has
/// a home screen and a preferences screen, and a two-tab bar pinned to the bottom of a phone for
/// that is furniture, not navigation -- their second destination is already a row on the home
/// screen. Service breaks stay a home-screen tile for the same reason: it is the one screen here
/// that writes something irreversible, and it should be opened on purpose rather than sat one
/// mis-tap away from every other screen.
class AppNavBar extends ConsumerWidget {
  const AppNavBar({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context)!;
    final managesATeam = ref.watch(managesATeamProvider).valueOrNull ?? false;
    if (!managesATeam) return const SizedBox.shrink();

    final destinations = _managerDestinations;
    final location = GoRouterState.of(context).matchedLocation;
    final selected = destinations.indexWhere((d) => d.route == location);

    // The hairline the AppBar draws at the top of the screen, mirrored: the bar shares the page's
    // colour so the screen is one surface, and without a rule the list above would run into it.
    return DecoratedBox(
      decoration: BoxDecoration(
        border: Border(top: BorderSide(color: Theme.of(context).colorScheme.outlineVariant)),
      ),
      child: NavigationBar(
        // -1 while on a screen the bar does not list; NavigationBar needs a valid index, and leaving
        // it on the previous one would light up a tab the user is not looking at.
        selectedIndex: selected < 0 ? 0 : selected,
        onDestinationSelected: (index) {
          final route = destinations[index].route;
          if (route != location) context.go(route);
        },
        destinations: [
          for (final destination in destinations)
            NavigationDestination(
              icon: Icon(destination.icon),
              selectedIcon: Icon(destination.selectedIcon),
              label: destination.label(l10n),
              // The visible label is not reaching the accessibility tree on its own here -- the
              // tabs came through an accessibility dump as unnamed buttons, which is a row of
              // five identical "button" announcements for anyone using a screen reader.
              tooltip: destination.label(l10n),
            ),
        ],
      ),
    );
  }
}
