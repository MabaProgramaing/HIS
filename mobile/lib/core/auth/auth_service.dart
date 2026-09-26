import 'package:cookie_jar/cookie_jar.dart';
import 'package:dio/dio.dart';
import 'package:dio_cookie_manager/dio_cookie_manager.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import '../config/env.dart';
import 'session.dart';

/// Supplied by main(), which builds the jar once the app-support directory is
/// known. A persisted jar is what makes the session survive a restart -- see
/// [AuthService] for why the refresh token can live nowhere else.
final cookieJarProvider = Provider<CookieJar>(
  (ref) => throw StateError('cookieJarProvider must be overridden in main()'),
);

final secureStorageProvider =
    Provider<FlutterSecureStorage>((ref) => const FlutterSecureStorage());

final authServiceProvider = Provider<AuthService>((ref) {
  final jar = ref.watch(cookieJarProvider);
  final dio = Dio(
    BaseOptions(
      baseUrl: Env.apiRoot,
      connectTimeout: const Duration(seconds: 15),
      receiveTimeout: const Duration(seconds: 20),
    ),
  )..interceptors.add(CookieManager(jar));

  return AuthService(dio, jar, ref.watch(secureStorageProvider));
});

/// Talks to the API's own auth endpoints.
///
/// The API was built for the web apps and keeps the refresh token in an HttpOnly
/// cookie guarded by a double-submit CSRF cookie (AuthController.SetSessionCookies).
/// Rather than add a mobile-only endpoint that returns the refresh token in the
/// body -- a backend change that would also weaken that guard -- this app behaves
/// like the browser the API expects: a persisted cookie jar holds the refresh
/// cookie, and every refresh echoes the readable XSRF-TOKEN cookie back in the
/// X-XSRF-TOKEN header. The access token is short-lived and is what the app
/// actually sends, so it is the only credential kept in secure storage.
class AuthService {
  AuthService(this._dio, this._jar, this._storage);

  static const _sessionKey = 'session';

  final Dio _dio;
  final CookieJar _jar;
  final FlutterSecureStorage _storage;

  Session? _current;
  Session? get current => _current;

  Future<Session?>? _inFlightRefresh;

  Future<Session> login(String username, String password) async {
    final Response<dynamic> response;
    try {
      response = await _dio.post<dynamic>(
        '/auth/login',
        data: {'username': username, 'password': password},
      );
    } on DioException catch (error) {
      final status = error.response?.statusCode;
      if (status == 429) {
        throw TooManyAttemptsException(_retryAfter(error.response));
      }
      if (status == 400 || status == 401 || status == 403) {
        throw const InvalidCredentialsException();
      }
      rethrow;
    }

    final body = (response.data as Map).cast<String, dynamic>();
    if (body['requiresMfa'] == true) throw const MfaRequiredException();

    return _remember(Session.fromJson(body));
  }

  /// Trades the refresh cookie for a new access token. Returns null when there is
  /// no usable session left, in which case the stored one has been cleared.
  ///
  /// Single-flighted on purpose. The API rotates BOTH the refresh cookie and the
  /// CSRF cookie on every refresh (verified against a running API), so two
  /// requests expiring at once would race: the first rotates the pair, the second
  /// presents the CSRF token it read a moment earlier, gets Auth.CsrfMismatch,
  /// and signs a perfectly valid session out. Callers share one refresh instead.
  Future<Session?> refresh() =>
      _inFlightRefresh ??=
          _refresh().whenComplete(() => _inFlightRefresh = null);

  Future<Session?> _refresh() async {
    final csrf = await _csrfToken();
    if (csrf == null) {
      await clear();
      return null;
    }

    try {
      final response = await _dio.post<dynamic>(
        '/auth/refresh',
        options: Options(headers: {'X-XSRF-TOKEN': csrf}),
      );
      return await _remember(
        Session.fromJson((response.data as Map).cast<String, dynamic>()),
      );
    } on DioException {
      await clear();
      return null;
    }
  }

  /// The stored session if it is still good, a refreshed one if it is not, or
  /// null when the app should show the login screen.
  Future<Session?> restore() async {
    final raw = await _storage.read(key: _sessionKey);
    if (raw == null) return null;

    final Session stored;
    try {
      stored = Session.decode(raw);
    } on FormatException {
      await clear();
      return null;
    }

    if (!stored.isExpired) {
      _current = stored;
      return stored;
    }
    return refresh();
  }

  Future<void> logout() async {
    final csrf = await _csrfToken();
    try {
      await _dio.post<dynamic>(
        '/auth/logout',
        options: Options(headers: {if (csrf != null) 'X-XSRF-TOKEN': csrf}),
      );
    } on DioException {
      // The server-side revoke is best effort; the local session goes either way.
    }
    await clear();
  }

  Future<void> clear() async {
    _current = null;
    await _storage.delete(key: _sessionKey);
    await _jar.deleteAll();
  }

  Future<Session> _remember(Session session) async {
    _current = session;
    await _storage.write(key: _sessionKey, value: session.encode());
    return session;
  }

  /// The API always sets Retry-After on a 429, falling back to its own window
  /// length when the refused lease carries no wait of its own. Treat a missing or
  /// unparsable header as that same one-minute window rather than as no wait.
  static Duration _retryAfter(Response<dynamic>? response) {
    final header = response?.headers.value('retry-after');
    final seconds = int.tryParse(header?.trim() ?? '');
    return Duration(seconds: seconds != null && seconds > 0 ? seconds : 60);
  }

  /// Read fresh on every call, never cached: the API hands out a new CSRF cookie
  /// with each refresh, and the cookie manager has already written it to the jar.
  /// Loaded for the auth path specifically, because the refresh cookie is scoped
  /// to `/api/v1/auth` rather than to the whole site.
  Future<String?> _csrfToken() async {
    final cookies = await _jar.loadForRequest(Uri.parse('${Env.apiRoot}/auth/refresh'));
    for (final cookie in cookies) {
      if (cookie.name == 'XSRF-TOKEN') return cookie.value;
    }
    return null;
  }
}
