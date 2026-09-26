// ignore: unused_import
import 'package:intl/intl.dart' as intl;
import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for English (`en`).
class AppLocalizationsEn extends AppLocalizations {
  AppLocalizationsEn([String locale = 'en']) : super(locale);

  @override
  String get appTitle => 'Human Resources';

  @override
  String get signInTitle => 'Sign in';

  @override
  String get signInSubtitle => 'GreenLand Health Information System';

  @override
  String get username => 'Username';

  @override
  String get password => 'Password';

  @override
  String get signIn => 'Sign in';

  @override
  String get signOut => 'Sign out';

  @override
  String get usernameRequired => 'Enter your username';

  @override
  String get passwordRequired => 'Enter your password';

  @override
  String get signInFailed =>
      'Could not sign in. Check your username and password.';

  @override
  String get networkFailed =>
      'Could not reach the server. Check your connection.';

  @override
  String get mfaNotSupportedYet =>
      'This account requires a two-factor code, which the app does not support yet. Use the web site.';

  @override
  String tooManyAttempts(int seconds) {
    return 'Too many attempts. Try again in $seconds seconds.';
  }

  @override
  String homeGreeting(String name) {
    return 'Hello, $name';
  }

  @override
  String get homePlaceholder => 'The screens are built in the next phase.';

  @override
  String get languageToggle => 'عربي';
}
