// ignore: unused_import
import 'package:intl/intl.dart' as intl;
import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for Arabic (`ar`).
class AppLocalizationsAr extends AppLocalizations {
  AppLocalizationsAr([String locale = 'ar']) : super(locale);

  @override
  String get appTitle => 'الموارد البشرية';

  @override
  String get signInTitle => 'تسجيل الدخول';

  @override
  String get signInSubtitle => 'نظام غرين لاند للمعلومات الصحية';

  @override
  String get username => 'اسم المستخدم';

  @override
  String get password => 'كلمة المرور';

  @override
  String get signIn => 'دخول';

  @override
  String get signOut => 'تسجيل الخروج';

  @override
  String get usernameRequired => 'أدخل اسم المستخدم';

  @override
  String get passwordRequired => 'أدخل كلمة المرور';

  @override
  String get signInFailed =>
      'تعذّر تسجيل الدخول. تحقّق من اسم المستخدم وكلمة المرور.';

  @override
  String get networkFailed => 'تعذّر الوصول إلى الخادم. تحقّق من اتصالك.';

  @override
  String get mfaNotSupportedYet =>
      'هذا الحساب يتطلّب رمز تحقّق ثنائي، وهو غير مدعوم في التطبيق بعد. استخدم موقع الويب.';

  @override
  String tooManyAttempts(int seconds) {
    return 'محاولات كثيرة. أعد المحاولة بعد $seconds ثانية.';
  }

  @override
  String homeGreeting(String name) {
    return 'أهلاً، $name';
  }

  @override
  String get homePlaceholder => 'الشاشات تُبنى في المرحلة القادمة.';

  @override
  String get languageToggle => 'EN';
}
