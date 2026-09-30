import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/app/app.dart';
import 'package:greenland_hr/core/auth/auth_controller.dart';
import 'package:greenland_hr/core/auth/auth_service.dart';
import 'package:greenland_hr/main.dart';
import 'package:integration_test/integration_test.dart';

/// Drives the shipped app against a real API on a real device. Nothing here is
/// mocked: a real login, a real HttpOnly refresh cookie in a real persisted jar,
/// a real access token in real secure storage.
///
///   flutter test integration_test/login_test.dart -d emulator-5554 \
///     --dart-define=API_BASE_URL=http://10.0.2.2:5080 \
///     --dart-define=TEST_USERNAME=admin --dart-define=TEST_PASSWORD=admin123
void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  const username = String.fromEnvironment('TEST_USERNAME');
  const password = String.fromEnvironment('TEST_PASSWORD');

  testWidgets('signs in, lands on home, and signs back out', (tester) async {
    final container = ProviderContainer(overrides: await bootstrapOverrides());
    addTearDown(container.dispose);

    await tester.pumpWidget(
      UncontrolledProviderScope(
        container: container,
        child: const GreenLandHrApp(),
      ),
    );
    await tester.pumpAndSettle();

    // No stored session yet, so the router settles on the login form.
    expect(find.byType(TextFormField), findsNWidgets(2));

    await tester.enterText(find.byType(TextFormField).first, username);
    await tester.enterText(find.byType(TextFormField).last, password);
    await tester.pumpAndSettle();

    await tester.tap(find.byType(FilledButton));
    await tester.pumpAndSettle(const Duration(seconds: 10));

    final session = container.read(authControllerProvider).valueOrNull;
    expect(session, isNotNull, reason: 'the API rejected the sign-in');
    expect(session!.username, username);
    expect(session.accessToken, isNotEmpty);
    expect(session.accessTokenExpiresAt.isAfter(DateTime.now()), isTrue);
    expect(find.byIcon(Icons.logout), findsOneWidget);

    // The refresh cookie the API set must be usable on its own.
    final refreshed = await container.read(authServiceProvider).refresh();
    expect(refreshed, isNotNull, reason: 'refresh with the CSRF cookie failed');
    expect(refreshed!.accessToken, isNotEmpty);

    // Leave no live session behind on the server.
    await container.read(authControllerProvider.notifier).signOut();
    await tester.pumpAndSettle();
    expect(container.read(authControllerProvider).valueOrNull, isNull);
  });
}
