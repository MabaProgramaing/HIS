import 'package:cookie_jar/cookie_jar.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:path_provider/path_provider.dart';

import 'app/app.dart';
import 'core/auth/auth_service.dart';

/// Built before the first frame rather than lazily in a provider, because the
/// cookie jar has to be on disk before the first request: the refresh cookie it
/// holds is what restores a session across restarts. Shared with the integration
/// test so the test drives the same wiring the app ships with.
Future<List<Override>> bootstrapOverrides() async {
  final directory = await getApplicationSupportDirectory();
  final jar = PersistCookieJar(
    storage: FileStorage('${directory.path}/cookies/'),
  );
  return [cookieJarProvider.overrideWithValue(jar)];
}

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();

  runApp(
    ProviderScope(
      overrides: await bootstrapOverrides(),
      child: const GreenLandHrApp(),
    ),
  );
}
