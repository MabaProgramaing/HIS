import 'package:flutter_test/flutter_test.dart';
import 'package:greenland_hr/core/auth/session.dart';

void main() {
  const loginResponse = {
    'userId': '8f14e45f-ceea-467a-9575-2e9e5c8f8f8f',
    'username': 'nora.k',
    'moduleAccess': ['hr', 'emr'],
    'accessToken': 'header.payload.signature',
    'accessTokenExpiresAt': '2026-09-26T12:30:00+00:00',
  };

  group('Session.fromJson', () {
    test('reads the shape AuthController.CompleteLogin actually returns', () {
      final session = Session.fromJson(loginResponse);

      expect(session.username, 'nora.k');
      expect(session.moduleAccess, ['hr', 'emr']);
      expect(session.accessToken, 'header.payload.signature');
      expect(session.accessTokenExpiresAt.isUtc, isTrue);
    });

    test('tolerates a user with no module access', () {
      final session = Session.fromJson({...loginResponse, 'moduleAccess': []});

      expect(session.moduleAccess, isEmpty);
    });
  });

  test('survives the round trip through secure storage', () {
    final restored = Session.decode(Session.fromJson(loginResponse).encode());

    expect(restored.userId, loginResponse['userId']);
    expect(restored.username, loginResponse['username']);
    expect(restored.moduleAccess, loginResponse['moduleAccess']);
    expect(restored.accessToken, loginResponse['accessToken']);
    expect(
      restored.accessTokenExpiresAt,
      DateTime.parse(loginResponse['accessTokenExpiresAt']! as String),
    );
  });

  group('isExpired', () {
    test('is true once the stated expiry has passed', () {
      final session = Session.fromJson({
        ...loginResponse,
        'accessTokenExpiresAt':
            DateTime.now().subtract(const Duration(minutes: 1)).toIso8601String(),
      });

      expect(session.isExpired, isTrue);
    });

    test('is false while the token is still inside its window', () {
      final session = Session.fromJson({
        ...loginResponse,
        'accessTokenExpiresAt':
            DateTime.now().add(const Duration(minutes: 10)).toIso8601String(),
      });

      expect(session.isExpired, isFalse);
    });
  });
}
