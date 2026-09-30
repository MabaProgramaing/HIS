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

  /// The session died under us -- the access token expired and the refresh could not replace it,
  /// so there is nothing left to authenticate with. Without this the app keeps rendering a
  /// signed-in screen whose every request fails, and the only escape is a sign-out button on a
  /// screen that cannot load: the router has to be told, or the user is stuck.
  void sessionEnded() {
    if (state.valueOrNull != null) state = const AsyncValue.data(null);
  }

  Future<void> signOut() async {
    await ref.read(authServiceProvider).logout();
    state = const AsyncValue.data(null);
  }
}
