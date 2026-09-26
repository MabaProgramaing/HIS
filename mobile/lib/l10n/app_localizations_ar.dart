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
  String get languageToggle => 'EN';

  @override
  String get greetingMorning => 'صباح الخير';

  @override
  String get greetingEvening => 'مساء الخير';

  @override
  String get nextShift => 'مناوبتي القادمة';

  @override
  String get noUpcomingShift => 'لا توجد مناوبة قادمة على جدول منشور.';

  @override
  String get dayToday => 'اليوم';

  @override
  String get dayTomorrow => 'غدًا';

  @override
  String shiftLength(String hours) {
    return '$hours ساعة';
  }

  @override
  String get leaveBalance => 'رصيد الإجازة';

  @override
  String get daysUnit => 'يومًا';

  @override
  String get noLeaveBalance => 'لا يوجد رصيد مسجَّل';

  @override
  String credentialExpiresIn(String name, int days) {
    return '$name ينتهي بعد $days يومًا';
  }

  @override
  String credentialExpiresToday(String name) {
    return '$name ينتهي اليوم';
  }

  @override
  String get credentialExpiryConsequence =>
      'بعد انتهائه تسقط مناوباتك من مجمّع التغطية.';

  @override
  String get credentialProfessionalLicense => 'الترخيص المهني';

  @override
  String get credentialGeneric => 'الاعتماد';

  @override
  String get payslips => 'قسيمة الراتب';

  @override
  String get payslipsNone => 'لا توجد قسائم بعد';

  @override
  String payslipsCount(int count) {
    return '$count قسيمة';
  }

  @override
  String get loadFailed => 'تعذّر تحميل بياناتك.';

  @override
  String get retry => 'إعادة المحاولة';
}
