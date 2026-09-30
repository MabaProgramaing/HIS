import 'dart:convert';

/// What POST /auth/login and POST /auth/refresh return in the body. The refresh
/// token itself is deliberately absent: the API only ever puts it in an HttpOnly
/// cookie, which the cookie jar holds and this app never reads.
class Session {
  const Session({
    required this.userId,
    required this.username,
    required this.moduleAccess,
    required this.accessToken,
    required this.accessTokenExpiresAt,
  });

  final String userId;
  final String username;
  final List<String> moduleAccess;
  final String accessToken;
  final DateTime accessTokenExpiresAt;

  bool get isExpired => DateTime.now().isAfter(accessTokenExpiresAt);

  factory Session.fromJson(Map<String, dynamic> json) => Session(
        userId: json['userId'] as String,
        username: json['username'] as String,
        moduleAccess:
            (json['moduleAccess'] as List<dynamic>? ?? const []).cast<String>(),
        accessToken: json['accessToken'] as String,
        accessTokenExpiresAt:
            DateTime.parse(json['accessTokenExpiresAt'] as String),
      );

  Map<String, dynamic> toJson() => {
        'userId': userId,
        'username': username,
        'moduleAccess': moduleAccess,
        'accessToken': accessToken,
        'accessTokenExpiresAt': accessTokenExpiresAt.toIso8601String(),
      };

  String encode() => jsonEncode(toJson());

  static Session decode(String raw) =>
      Session.fromJson(jsonDecode(raw) as Map<String, dynamic>);
}

/// Raised when the API answers a correct password with "this account still needs
/// its MFA code". The app cannot finish that exchange yet, so it says so instead
/// of failing as if the password were wrong.
class MfaRequiredException implements Exception {
  const MfaRequiredException();
}

/// Raised when the credentials themselves were rejected.
class InvalidCredentialsException implements Exception {
  const InvalidCredentialsException();
}

/// Raised when the API's credential rate limit refuses the attempt (HIS-148:
/// 5 a minute against one username, 10 a minute from one IP). It answers 429
/// with a Retry-After the client is meant to act on, so the wait is carried
/// here rather than thrown away -- being told "try again in 40 seconds" is a
/// different thing from being told the password was wrong.
class TooManyAttemptsException implements Exception {
  const TooManyAttemptsException(this.retryAfter);

  final Duration retryAfter;
}
