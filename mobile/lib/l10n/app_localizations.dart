import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:intl/intl.dart' as intl;

import 'app_localizations_ar.dart';
import 'app_localizations_en.dart';

// ignore_for_file: type=lint

/// Callers can lookup localized strings with an instance of AppLocalizations
/// returned by `AppLocalizations.of(context)`.
///
/// Applications need to include `AppLocalizations.delegate()` in their app's
/// `localizationDelegates` list, and the locales they support in the app's
/// `supportedLocales` list. For example:
///
/// ```dart
/// import 'l10n/app_localizations.dart';
///
/// return MaterialApp(
///   localizationsDelegates: AppLocalizations.localizationsDelegates,
///   supportedLocales: AppLocalizations.supportedLocales,
///   home: MyApplicationHome(),
/// );
/// ```
///
/// ## Update pubspec.yaml
///
/// Please make sure to update your pubspec.yaml to include the following
/// packages:
///
/// ```yaml
/// dependencies:
///   # Internationalization support.
///   flutter_localizations:
///     sdk: flutter
///   intl: any # Use the pinned version from flutter_localizations
///
///   # Rest of dependencies
/// ```
///
/// ## iOS Applications
///
/// iOS applications define key application metadata, including supported
/// locales, in an Info.plist file that is built into the application bundle.
/// To configure the locales supported by your app, you’ll need to edit this
/// file.
///
/// First, open your project’s ios/Runner.xcworkspace Xcode workspace file.
/// Then, in the Project Navigator, open the Info.plist file under the Runner
/// project’s Runner folder.
///
/// Next, select the Information Property List item, select Add Item from the
/// Editor menu, then select Localizations from the pop-up menu.
///
/// Select and expand the newly-created Localizations item then, for each
/// locale your application supports, add a new item and select the locale
/// you wish to add from the pop-up menu in the Value field. This list should
/// be consistent with the languages listed in the AppLocalizations.supportedLocales
/// property.
abstract class AppLocalizations {
  AppLocalizations(String locale)
    : localeName = intl.Intl.canonicalizedLocale(locale.toString());

  final String localeName;

  static AppLocalizations? of(BuildContext context) {
    return Localizations.of<AppLocalizations>(context, AppLocalizations);
  }

  static const LocalizationsDelegate<AppLocalizations> delegate =
      _AppLocalizationsDelegate();

  /// A list of this localizations delegate along with the default localizations
  /// delegates.
  ///
  /// Returns a list of localizations delegates containing this delegate along with
  /// GlobalMaterialLocalizations.delegate, GlobalCupertinoLocalizations.delegate,
  /// and GlobalWidgetsLocalizations.delegate.
  ///
  /// Additional delegates can be added by appending to this list in
  /// MaterialApp. This list does not have to be used at all if a custom list
  /// of delegates is preferred or required.
  static const List<LocalizationsDelegate<dynamic>> localizationsDelegates =
      <LocalizationsDelegate<dynamic>>[
        delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
      ];

  /// A list of this localizations delegate's supported locales.
  static const List<Locale> supportedLocales = <Locale>[
    Locale('ar'),
    Locale('en'),
  ];

  /// The app name shown in the task switcher and the login header
  ///
  /// In ar, this message translates to:
  /// **'الموارد البشرية'**
  String get appTitle;

  /// Login screen heading
  ///
  /// In ar, this message translates to:
  /// **'تسجيل الدخول'**
  String get signInTitle;

  /// Login screen subheading naming the system
  ///
  /// In ar, this message translates to:
  /// **'نظام غرين لاند للمعلومات الصحية'**
  String get signInSubtitle;

  /// Username field label
  ///
  /// In ar, this message translates to:
  /// **'اسم المستخدم'**
  String get username;

  /// Password field label
  ///
  /// In ar, this message translates to:
  /// **'كلمة المرور'**
  String get password;

  /// Submit button on the login form
  ///
  /// In ar, this message translates to:
  /// **'دخول'**
  String get signIn;

  /// Sign out action
  ///
  /// In ar, this message translates to:
  /// **'تسجيل الخروج'**
  String get signOut;

  /// Validation message for an empty username
  ///
  /// In ar, this message translates to:
  /// **'أدخل اسم المستخدم'**
  String get usernameRequired;

  /// Validation message for an empty password
  ///
  /// In ar, this message translates to:
  /// **'أدخل كلمة المرور'**
  String get passwordRequired;

  /// Shown when the credentials are rejected
  ///
  /// In ar, this message translates to:
  /// **'تعذّر تسجيل الدخول. تحقّق من اسم المستخدم وكلمة المرور.'**
  String get signInFailed;

  /// Shown when the request never reached the API
  ///
  /// In ar, this message translates to:
  /// **'تعذّر الوصول إلى الخادم. تحقّق من اتصالك.'**
  String get networkFailed;

  /// Shown when the API says the account needs an MFA step the app cannot complete yet
  ///
  /// In ar, this message translates to:
  /// **'هذا الحساب يتطلّب رمز تحقّق ثنائي، وهو غير مدعوم في التطبيق بعد. استخدم موقع الويب.'**
  String get mfaNotSupportedYet;

  /// Shown when the API rate-limits the sign-in attempt
  ///
  /// In ar, this message translates to:
  /// **'محاولات كثيرة. أعد المحاولة بعد {seconds} ثانية.'**
  String tooManyAttempts(int seconds);

  /// Label of the button that switches to the other language
  ///
  /// In ar, this message translates to:
  /// **'EN'**
  String get languageToggle;

  /// Greeting above the employee's name before noon
  ///
  /// In ar, this message translates to:
  /// **'صباح الخير'**
  String get greetingMorning;

  /// Greeting above the employee's name from noon onwards
  ///
  /// In ar, this message translates to:
  /// **'مساء الخير'**
  String get greetingEvening;

  /// Heading of the next-shift card
  ///
  /// In ar, this message translates to:
  /// **'مناوبتي القادمة'**
  String get nextShift;

  /// Shown when no published roster has a future shift for this employee
  ///
  /// In ar, this message translates to:
  /// **'لا توجد مناوبة قادمة على جدول منشور.'**
  String get noUpcomingShift;

  /// Date label when the shift is today
  ///
  /// In ar, this message translates to:
  /// **'اليوم'**
  String get dayToday;

  /// Date label when the shift is tomorrow
  ///
  /// In ar, this message translates to:
  /// **'غدًا'**
  String get dayTomorrow;

  /// How long the shift runs
  ///
  /// In ar, this message translates to:
  /// **'{hours} ساعة'**
  String shiftLength(String hours);

  /// Label of the leave balance figure
  ///
  /// In ar, this message translates to:
  /// **'رصيد الإجازة'**
  String get leaveBalance;

  /// Unit under the leave balance figure
  ///
  /// In ar, this message translates to:
  /// **'يومًا'**
  String get daysUnit;

  /// Shown when no leave balance row exists for this employee
  ///
  /// In ar, this message translates to:
  /// **'لا يوجد رصيد مسجَّل'**
  String get noLeaveBalance;

  /// Warning headline for a credential approaching its expiry
  ///
  /// In ar, this message translates to:
  /// **'{name} ينتهي بعد {days} يومًا'**
  String credentialExpiresIn(String name, int days);

  /// Warning headline when the credential expires today
  ///
  /// In ar, this message translates to:
  /// **'{name} ينتهي اليوم'**
  String credentialExpiresToday(String name);

  /// What actually happens when the credential lapses
  ///
  /// In ar, this message translates to:
  /// **'بعد انتهائه تسقط مناوباتك من مجمّع التغطية.'**
  String get credentialExpiryConsequence;

  /// Name for a ProfessionalLicense credential
  ///
  /// In ar, this message translates to:
  /// **'الترخيص المهني'**
  String get credentialProfessionalLicense;

  /// Fallback name for a credential category with no translation yet
  ///
  /// In ar, this message translates to:
  /// **'الاعتماد'**
  String get credentialGeneric;

  /// Payslip tile label
  ///
  /// In ar, this message translates to:
  /// **'قسيمة الراتب'**
  String get payslips;

  /// Payslip tile subtitle when the employee has none
  ///
  /// In ar, this message translates to:
  /// **'لا توجد قسائم بعد'**
  String get payslipsNone;

  /// Payslip tile subtitle with how many exist
  ///
  /// In ar, this message translates to:
  /// **'{count} قسيمة'**
  String payslipsCount(int count);

  /// Shown when the home screen's requests fail
  ///
  /// In ar, this message translates to:
  /// **'تعذّر تحميل بياناتك.'**
  String get loadFailed;

  /// Retry button on the error state
  ///
  /// In ar, this message translates to:
  /// **'إعادة المحاولة'**
  String get retry;
}

class _AppLocalizationsDelegate
    extends LocalizationsDelegate<AppLocalizations> {
  const _AppLocalizationsDelegate();

  @override
  Future<AppLocalizations> load(Locale locale) {
    return SynchronousFuture<AppLocalizations>(lookupAppLocalizations(locale));
  }

  @override
  bool isSupported(Locale locale) =>
      <String>['ar', 'en'].contains(locale.languageCode);

  @override
  bool shouldReload(_AppLocalizationsDelegate old) => false;
}

AppLocalizations lookupAppLocalizations(Locale locale) {
  // Lookup logic when only language code is specified.
  switch (locale.languageCode) {
    case 'ar':
      return AppLocalizationsAr();
    case 'en':
      return AppLocalizationsEn();
  }

  throw FlutterError(
    'AppLocalizations.delegate failed to load unsupported locale "$locale". This is likely '
    'an issue with the localizations generation tool. Please file an issue '
    'on GitHub with a reproducible sample app and the gen-l10n configuration '
    'that was used.',
  );
}
