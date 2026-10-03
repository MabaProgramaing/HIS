import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/app/app_nav_bar.dart';
import 'package:greenland_hr/core/auth/auth_controller.dart';
import 'package:greenland_hr/core/auth/session.dart';
import 'package:greenland_hr/features/home/ess_repository.dart';

/// Answers every request with one status and one body, which is all these cases turn on.
class _FixedAdapter implements HttpClientAdapter {
  _FixedAdapter(this.statusCode, this.body);

  final int statusCode;
  final Object? body;

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async =>
      ResponseBody.fromString(
        jsonEncode(body),
        statusCode,
        headers: {
          Headers.contentTypeHeader: [Headers.jsonContentType],
        },
      );

  @override
  void close({bool force = false}) {}
}


/// Answers each call from a script, so one repository can stand for two different accounts.
class _ScriptedAdapter implements HttpClientAdapter {
  _ScriptedAdapter(this.answers);

  final List<(int, Object?)> answers;
  int calls = 0;

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    final (statusCode, body) = answers[calls.clamp(0, answers.length - 1)];
    calls++;
    return ResponseBody.fromString(
      jsonEncode(body),
      statusCode,
      headers: {
        Headers.contentTypeHeader: [Headers.jsonContentType],
      },
    );
  }

  @override
  void close({bool force = false}) {}
}

/// Signed out until a test says otherwise, with no storage or network behind it.
class _FakeAuth extends AuthController {
  @override
  Future<Session?> build() async => null;

  void signInAs(String username) => state = AsyncValue.data(Session(
        userId: username,
        username: username,
        moduleAccess: const ['hr'],
        accessToken: 'token',
        accessTokenExpiresAt: DateTime.now().add(const Duration(hours: 1)),
      ));
}

EssRepository repositoryAnswering(int statusCode, Object? body) {
  final dio = Dio()..httpClientAdapter = _FixedAdapter(statusCode, body);
  return EssRepository(dio);
}

void main() {
  group('whether this account manages anyone', () {
    test('a refused MSS read means not a manager, not a broken home screen', () async {
      // The baseline `Employee` role granted on account link holds hr:ess:access and not
      // hr:mss:access, so this is the answer for most of the staff who will ever open the app.
      // The home screen is assembled from one `.wait`, so a refusal let through here is a home
      // screen that will not load for an ordinary employee at all.
      final repository = repositoryAnswering(403, {
        'type': 'Auth.Forbidden',
        'detail': "Missing required permission 'hr:mss:access'.",
      });

      expect(await repository.managesATeam(), isFalse);
    });

    test('a team with a roster is a manager', () async {
      final repository = repositoryAnswering(200, [
        {'id': 'period-1', 'orgUnitName': 'ICU-3', 'status': 'Published'},
      ]);

      expect(await repository.managesATeam(), isTrue);
    });

    test('permission granted but nobody reporting in is still not a manager', () async {
      final repository = repositoryAnswering(200, <Object>[]);

      expect(await repository.managesATeam(), isFalse);
    });

    test('a server that is down is not reported as "not a manager"', () async {
      // Only 403 carries the meaning being read here. Swallowing anything else would turn an
      // outage into a quietly smaller app, with no error anywhere to say why.
      final repository = repositoryAnswering(500, {'detail': 'boom'});

      expect(repository.managesATeam(), throwsA(isA<DioException>()));
    });
  });

  group('the answer the navigation bar is built from', () {
    test('is asked again when a different person signs in', () async {
      // It is cached on purpose -- every screen builds the bar -- and the cache used to outlive
      // the account it was about: sign out of an employee's app, sign in as a manager, and the
      // manager got the employee's navigation, which is no navigation at all.
      final adapter = _ScriptedAdapter([
        (403, {'detail': "Missing required permission 'hr:mss:access'."}),
        (200, [
          {'id': 'period-1'},
        ]),
      ]);
      final container = ProviderContainer(overrides: [
        authControllerProvider.overrideWith(_FakeAuth.new),
        essRepositoryProvider.overrideWithValue(
          EssRepository(Dio()..httpClientAdapter = adapter),
        ),
      ]);
      addTearDown(container.dispose);

      // Settled first, so the answer below is the one asked for a signed-out app rather than one
      // asked while the restore was still in flight.
      await container.read(authControllerProvider.future);

      expect(await container.read(managesATeamProvider.future), isFalse);

      (container.read(authControllerProvider.notifier) as _FakeAuth).signInAs('noura.k');

      expect(await container.read(managesATeamProvider.future), isTrue);
      expect(adapter.calls, 2);
    });
  });
}
