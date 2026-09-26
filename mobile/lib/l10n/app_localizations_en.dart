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
  String get languageToggle => 'عربي';

  @override
  String get greetingMorning => 'Good morning';

  @override
  String get greetingEvening => 'Good evening';

  @override
  String get nextShift => 'My next shift';

  @override
  String get noUpcomingShift => 'No upcoming shift on a published roster.';

  @override
  String get dayToday => 'Today';

  @override
  String get dayTomorrow => 'Tomorrow';

  @override
  String shiftLength(String hours) {
    return '$hours hours';
  }

  @override
  String get leaveBalance => 'Leave balance';

  @override
  String get daysUnit => 'days';

  @override
  String get noLeaveBalance => 'No balance on record';

  @override
  String credentialExpiresIn(String name, int days) {
    return '$name expires in $days days';
  }

  @override
  String credentialExpiresToday(String name) {
    return '$name expires today';
  }

  @override
  String get credentialExpiryConsequence =>
      'Once it lapses your shifts drop out of the staffing pool.';

  @override
  String get credentialProfessionalLicense => 'Professional licence';

  @override
  String get credentialGeneric => 'Credential';

  @override
  String get payslips => 'Payslip';

  @override
  String get payslipsNone => 'None yet';

  @override
  String payslipsCount(int count) {
    return '$count available';
  }

  @override
  String get loadFailed => 'Could not load your details.';

  @override
  String get retry => 'Try again';
}
