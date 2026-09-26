import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'auth_service.dart';
import 'session.dart';

final authControllerProvider =
    AsyncNotifierProvider<AuthController, Session?>(AuthController.new);

/// The app's single source of truth for "is anyone signed in". The router
/// watches it; the login screen reads its error to know what to show.
class AuthController extends AsyncNotifier<Session?> {
  @override
  Future<Session?> build() => ref.read(authServiceProvider).restore();

  Future<void> signIn(String username, String password) async {
    final service = ref.read(authServiceProvider);
    state = const AsyncValue.loading();
    state = await AsyncValue.guard(() => service.login(username, password));
  }

  Future<void> signOut() async {
    await ref.read(authServiceProvider).logout();
    state = const AsyncValue.data(null);
  }
}
