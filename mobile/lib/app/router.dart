import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../core/auth/auth_controller.dart';
import '../features/auth/login_page.dart';
import '../features/home/home_page.dart';
import '../features/approvals/approvals_page.dart';
import '../features/attendance/attendance_page.dart';
import '../features/attendance/my_attendance_page.dart';
import '../features/employee/employee_page.dart';
import '../features/home/splash_page.dart';
import '../features/leave/leave_page.dart';
import '../features/open_shifts/open_shifts_page.dart';
import '../features/overtime/overtime_page.dart';
import '../features/pools/pools_page.dart';
import '../features/service_breaks/service_breaks_page.dart';
import '../features/preferences/preferences_page.dart';
import '../features/preferences/team_preferences_page.dart';

final routerProvider = Provider<GoRouter>((ref) {
  // go_router re-runs redirect when this ticks, which is how signing in or out
  // moves the user without any screen pushing a route itself.
  final authChanged = ValueNotifier(0);
  ref.listen(authControllerProvider, (_, __) => authChanged.value++);
  ref.onDispose(authChanged.dispose);

  return GoRouter(
    initialLocation: SplashPage.path,
    refreshListenable: authChanged,
    redirect: (context, state) {
      final auth = ref.read(authControllerProvider);
      final location = state.matchedLocation;

      // Still reading the stored session off disk.
      if (!auth.hasValue && !auth.hasError) {
        return location == SplashPage.path ? null : SplashPage.path;
      }

      final signedIn = auth.valueOrNull != null;
      if (!signedIn) return location == LoginPage.path ? null : LoginPage.path;
      if (location == LoginPage.path || location == SplashPage.path) {
        return HomePage.path;
      }
      return null;
    },
    routes: [
      GoRoute(
        path: SplashPage.path,
        builder: (context, state) => const SplashPage(),
      ),
      GoRoute(
        path: LoginPage.path,
        builder: (context, state) => const LoginPage(),
      ),
      GoRoute(
        path: HomePage.path,
        builder: (context, state) => const HomePage(),
        routes: [
          GoRoute(
            path: 'preferences',
            builder: (context, state) => const PreferencesPage(),
          ),
          GoRoute(
            path: 'approvals',
            builder: (context, state) => const ApprovalsPage(),
          ),
          GoRoute(
            path: 'attendance',
            builder: (context, state) => const AttendancePage(),
          ),
          GoRoute(
            path: 'employee',
            builder: (context, state) => const EmployeePage(),
          ),
          GoRoute(
            path: 'leave',
            builder: (context, state) => const LeavePage(),
          ),
          GoRoute(
            path: 'my-attendance',
            builder: (context, state) => const MyAttendancePage(),
          ),
          GoRoute(
            path: 'overtime',
            builder: (context, state) => const OvertimePage(),
          ),
          GoRoute(
            path: 'open-shifts',
            builder: (context, state) => const OpenShiftsPage(),
          ),
          GoRoute(
            path: 'staffing-pool',
            builder: (context, state) => const PoolsPage(),
          ),
          GoRoute(
            path: 'service-breaks',
            builder: (context, state) => const ServiceBreaksPage(),
          ),
          GoRoute(
            path: 'team-preferences',
            builder: (context, state) => const TeamPreferencesPage(),
          ),
        ],
      ),
    ],
  );
});
