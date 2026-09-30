import 'package:dio/dio.dart';
import 'package:dio_cookie_manager/dio_cookie_manager.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../auth/auth_controller.dart';
import '../auth/auth_service.dart';
import '../config/env.dart';

/// The Dio every feature calls the API through: it carries the access token, and
/// when the API says that token has expired it refreshes once and replays the
/// request. Auth's own endpoints do not go through here -- [AuthService] has its
/// own Dio, so a failing refresh can never recurse into itself.
final apiClientProvider = Provider<Dio>((ref) {
  final auth = ref.watch(authServiceProvider);
  final dio = Dio(
    BaseOptions(
      baseUrl: Env.apiRoot,
      connectTimeout: const Duration(seconds: 15),
      receiveTimeout: const Duration(seconds: 20),
    ),
  )..interceptors.add(CookieManager(ref.watch(cookieJarProvider)));

  const retriedFlag = 'retriedAfterRefresh';

  dio.interceptors.add(
    InterceptorsWrapper(
      onRequest: (options, handler) {
        final token = auth.current?.accessToken;
        if (token != null) options.headers['Authorization'] = 'Bearer $token';
        handler.next(options);
      },
      onError: (error, handler) async {
        final isExpiredToken = error.response?.statusCode == 401 &&
            error.requestOptions.extra[retriedFlag] != true;
        if (!isExpiredToken) return handler.next(error);

        final session = await auth.refresh();
        if (session == null) {
          // Read lazily: this provider is built from authService, and reaching for the controller
          // at build time would close the loop.
          ref.read(authControllerProvider.notifier).sessionEnded();
          return handler.next(error);
        }

        final options = error.requestOptions
          ..extra[retriedFlag] = true
          ..headers['Authorization'] = 'Bearer ${session.accessToken}';

        try {
          handler.resolve(await dio.fetch<dynamic>(options));
        } on DioException catch (retryError) {
          handler.next(retryError);
        }
      },
    ),
  );

  return dio;
});
