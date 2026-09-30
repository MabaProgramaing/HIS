/// Compile-time config via --dart-define, e.g.:
///   flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5080
///
/// One deployment serves this app, so the host is baked in at build time rather
/// than chosen at sign-in -- there is no facility picker and no server field on
/// the login screen. Nginx serves the API under /api on the same origin as the
/// web apps (frontend/nginx.conf), so the base URL is the plain host.
class Env {
  const Env._();

  static const apiBaseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'https://greenland.mabahosting.com',
  );

  static const apiVersion = 'v1';

  static String get apiRoot => '$apiBaseUrl/api/$apiVersion';
}
