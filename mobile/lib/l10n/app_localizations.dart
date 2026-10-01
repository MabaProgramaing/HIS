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

  /// Title of the scheduling preferences screen
  ///
  /// In ar, this message translates to:
  /// **'تفضيلات الجدولة'**
  String get preferencesTitle;

  /// Badge shown when nothing is on file yet
  ///
  /// In ar, this message translates to:
  /// **'لم تُرسل'**
  String get preferencesNotSubmitted;

  /// Badge shown when preferences are on file
  ///
  /// In ar, this message translates to:
  /// **'مُرسَلة'**
  String get preferencesOnFile;

  /// Heading of the date grid
  ///
  /// In ar, this message translates to:
  /// **'أيام لا أستطيع العمل فيها'**
  String get unavailableDaysTitle;

  /// Hint under the date grid heading
  ///
  /// In ar, this message translates to:
  /// **'اضغط اليوم لتحديده'**
  String get unavailableDaysHint;

  /// Legend for a selected day
  ///
  /// In ar, this message translates to:
  /// **'غير متاح'**
  String get unavailableLegend;

  /// Heading of the weekday chips
  ///
  /// In ar, this message translates to:
  /// **'أيام الراحة المفضَّلة'**
  String get preferredDaysOffTitle;

  /// Explains that this answer is a recurring weekday, not a date
  ///
  /// In ar, this message translates to:
  /// **'تتكرّر كل أسبوع، وليست تواريخ بعينها.'**
  String get preferredDaysOffHint;

  /// Running summary above the submit button
  ///
  /// In ar, this message translates to:
  /// **'{unavailable} يوم غير متاح · {daysOff} يوم راحة مفضَّل'**
  String preferencesSummary(int unavailable, int daysOff);

  /// The line that stops a preference being mistaken for approved leave
  ///
  /// In ar, this message translates to:
  /// **'التفضيل ليس موافقة: المخطِّط يراه وهو يوزّع المناوبات، والتغطية تبقى قرارها. الإجازة المعتمدة تُطلب من طلباتي لا من هنا.'**
  String get preferencesNotAnApproval;

  /// Submit button
  ///
  /// In ar, this message translates to:
  /// **'إرسال التفضيلات'**
  String get submitPreferences;

  /// Confirmation after a successful submission
  ///
  /// In ar, this message translates to:
  /// **'أُرسلت تفضيلاتك.'**
  String get preferencesSubmitted;

  /// Shown when the submission is refused
  ///
  /// In ar, this message translates to:
  /// **'تعذّر إرسال التفضيلات.'**
  String get preferencesSubmitFailed;

  /// Home screen tile that opens the preferences screen
  ///
  /// In ar, this message translates to:
  /// **'تفضيلات جدولتي'**
  String get openPreferences;

  /// No description provided for @weekdayMon.
  ///
  /// In ar, this message translates to:
  /// **'الإثنين'**
  String get weekdayMon;

  /// No description provided for @weekdayTue.
  ///
  /// In ar, this message translates to:
  /// **'الثلاثاء'**
  String get weekdayTue;

  /// No description provided for @weekdayWed.
  ///
  /// In ar, this message translates to:
  /// **'الأربعاء'**
  String get weekdayWed;

  /// No description provided for @weekdayThu.
  ///
  /// In ar, this message translates to:
  /// **'الخميس'**
  String get weekdayThu;

  /// No description provided for @weekdayFri.
  ///
  /// In ar, this message translates to:
  /// **'الجمعة'**
  String get weekdayFri;

  /// No description provided for @weekdaySat.
  ///
  /// In ar, this message translates to:
  /// **'السبت'**
  String get weekdaySat;

  /// No description provided for @weekdaySun.
  ///
  /// In ar, this message translates to:
  /// **'الأحد'**
  String get weekdaySun;

  /// Error state when the request never reached the API
  ///
  /// In ar, this message translates to:
  /// **'تعذّر الوصول إلى الخادم. تحقّق من اتصالك ثم أعد المحاولة.'**
  String get loadFailedOffline;

  /// Error state when the API answered with a failure
  ///
  /// In ar, this message translates to:
  /// **'الخادم ردّ بخطأ ({status}). حاول مرة أخرى.'**
  String loadFailedServer(int status);

  /// Title of the manager's view of team scheduling preferences
  ///
  /// In ar, this message translates to:
  /// **'تفضيلات فريقي'**
  String get teamPreferencesTitle;

  /// Shown when the manager has no team roster to resolve a unit from
  ///
  /// In ar, this message translates to:
  /// **'لا يوجد فريق مرتبط بجدول منشور.'**
  String get teamPreferencesEmpty;

  /// Home screen tile that opens the team preferences screen
  ///
  /// In ar, this message translates to:
  /// **'تفضيلات فريقي'**
  String get openTeamPreferences;

  /// Title of the manager approvals queue
  ///
  /// In ar, this message translates to:
  /// **'موافقات فريقي'**
  String get approvalsTitle;

  /// Filter chip showing every pending request
  ///
  /// In ar, this message translates to:
  /// **'الكل'**
  String get approvalsAll;

  /// Filter chip for leave requests
  ///
  /// In ar, this message translates to:
  /// **'إجازات'**
  String get approvalsLeave;

  /// Filter chip for attendance corrections
  ///
  /// In ar, this message translates to:
  /// **'حضور'**
  String get approvalsAttendance;

  /// Filter chip for overtime requests
  ///
  /// In ar, this message translates to:
  /// **'وقت إضافي'**
  String get approvalsOvertime;

  /// Filter chip for shift swap requests
  ///
  /// In ar, this message translates to:
  /// **'تبديل مناوبات'**
  String get approvalsShiftSwap;

  /// Two people exchange shifts
  ///
  /// In ar, this message translates to:
  /// **'تبديل مناوبة'**
  String get swapTypeSwap;

  /// The requester hands their shift over with nothing in return
  ///
  /// In ar, this message translates to:
  /// **'إهداء مناوبة'**
  String get swapTypeOffer;

  /// An open shift is claimed
  ///
  /// In ar, this message translates to:
  /// **'التقاط مناوبة'**
  String get swapTypePickup;

  /// The colleague on the other side of a swap, and the shift they give up
  ///
  /// In ar, this message translates to:
  /// **'مع {name} — {shift}'**
  String swapWith(String name, String shift);

  /// The colleague a shift is handed to, when they give up nothing in exchange
  ///
  /// In ar, this message translates to:
  /// **'إلى {name}'**
  String swapTo(String name);

  /// Count above the queue
  ///
  /// In ar, this message translates to:
  /// **'{count} طلبًا في انتظارك'**
  String approvalsWaiting(int count);

  /// Empty state of the approvals queue
  ///
  /// In ar, this message translates to:
  /// **'لا شيء في انتظار قرارك.'**
  String get approvalsNone;

  /// Says the queue is scoped to direct reports
  ///
  /// In ar, this message translates to:
  /// **'هذه الشاشة تعرض طلبات فريقك فقط.'**
  String get approvalsTeamOnly;

  /// Approve button
  ///
  /// In ar, this message translates to:
  /// **'موافقة'**
  String get approve;

  /// Reject button
  ///
  /// In ar, this message translates to:
  /// **'رفض'**
  String get reject;

  /// Dismisses a dialog without acting
  ///
  /// In ar, this message translates to:
  /// **'إلغاء'**
  String get cancel;

  /// Title of the dialog asking why a request is refused
  ///
  /// In ar, this message translates to:
  /// **'سبب الرفض'**
  String get rejectReasonTitle;

  /// Hint in the rejection reason field
  ///
  /// In ar, this message translates to:
  /// **'اكتب سببًا يفهمه الموظف'**
  String get rejectReasonHint;

  /// Confirmation after approving
  ///
  /// In ar, this message translates to:
  /// **'تمت الموافقة على طلب {name}.'**
  String approvalApproved(String name);

  /// Confirmation after rejecting
  ///
  /// In ar, this message translates to:
  /// **'رُفض طلب {name}.'**
  String approvalRejected(String name);

  /// Shown when a decision could not be recorded
  ///
  /// In ar, this message translates to:
  /// **'تعذّر تنفيذ القرار.'**
  String get approvalFailed;

  /// How long a request has waited, when raised today
  ///
  /// In ar, this message translates to:
  /// **'اليوم'**
  String get waitedToday;

  /// How long a request has waited
  ///
  /// In ar, this message translates to:
  /// **'منذ {days} يومًا'**
  String waitedDays(int days);

  /// Home screen tile that opens the approvals queue
  ///
  /// In ar, this message translates to:
  /// **'موافقات فريقي'**
  String get openApprovals;

  /// Title of the staffing pool eligibility screen
  ///
  /// In ar, this message translates to:
  /// **'مجمّع التغطية'**
  String get poolTitle;

  /// Shown when no active staffing pool exists
  ///
  /// In ar, this message translates to:
  /// **'لا يوجد مجمّع تغطية نشط.'**
  String get poolNone;

  /// Shown when the pool has no eligible departments configured
  ///
  /// In ar, this message translates to:
  /// **'لم تُحدَّد أقسام مؤهَّلة لهذا المجمّع.'**
  String get poolNoDepartments;

  /// Member count in the pool header
  ///
  /// In ar, this message translates to:
  /// **'{count} عضوًا'**
  String poolMembers(int count);

  /// Eligible department count
  ///
  /// In ar, this message translates to:
  /// **'{count} أقسام مؤهَّلة'**
  String poolDepartments(int count);

  /// Caption under the pass count
  ///
  /// In ar, this message translates to:
  /// **'يجتازون الفحص لـ{department}'**
  String poolPassing(String department);

  /// Shown when nobody is blocked
  ///
  /// In ar, this message translates to:
  /// **'كل الأعضاء المعروضين مؤهَّلون.'**
  String get poolAllPass;

  /// Says blocked members are listed with their reason rather than filtered out
  ///
  /// In ar, this message translates to:
  /// **'الباقون ظاهرون بسبب المنع، لا مخفيّون.'**
  String get poolBlockedShown;

  /// Verdict chip for a member who can cover the department
  ///
  /// In ar, this message translates to:
  /// **'مؤهَّل'**
  String get poolEligible;

  /// Verdict chip for a member who cannot
  ///
  /// In ar, this message translates to:
  /// **'غير مؤهَّل'**
  String get poolBlocked;

  /// Verdict chip for a member who can cover today but has a requirement lapsing soon
  ///
  /// In ar, this message translates to:
  /// **'مؤهَّل بتحذير'**
  String get poolWarned;

  /// A credential the member does not hold, or holds expired
  ///
  /// In ar, this message translates to:
  /// **'اعتماد مفقود أو منتهي الصلاحية: {requirement}'**
  String poolGapCredential(String requirement);

  /// A competency the member does not hold, or holds expired
  ///
  /// In ar, this message translates to:
  /// **'كفاءة مفقودة أو منتهية الصلاحية: {requirement}'**
  String poolGapCompetency(String requirement);

  /// Caption noting how many of the passing members have a requirement lapsing soon
  ///
  /// In ar, this message translates to:
  /// **'{count} منهم تسقط أهليتهم خلال شهر.'**
  String poolWarnedCount(int count);

  /// A credential the member holds today that lapses inside the lookahead window
  ///
  /// In ar, this message translates to:
  /// **'تنتهي صلاحية {requirement} {days, plural, =0{اليوم} =1{غداً} =2{بعد يومين} few{بعد {days} أيام} many{بعد {days} يوماً} other{بعد {days} يوم}} — وبعدها تسقط الأهلية في كل قسم يطلبها.'**
  String poolWarningCredential(String requirement, int days);

  /// A competency the member holds today that lapses inside the lookahead window
  ///
  /// In ar, this message translates to:
  /// **'تنتهي صلاحية {requirement} {days, plural, =0{اليوم} =1{غداً} =2{بعد يومين} few{بعد {days} أيام} many{بعد {days} يوماً} other{بعد {days} يوم}} — وبعدها تسقط الأهلية في هذا القسم.'**
  String poolWarningCompetency(String requirement, int days);

  /// Title of the leave screen
  ///
  /// In ar, this message translates to:
  /// **'إجازاتي'**
  String get leaveTitle;

  /// Button that opens the request form
  ///
  /// In ar, this message translates to:
  /// **'طلب إجازة'**
  String get leaveNew;

  /// Shown when the employee has never asked for leave
  ///
  /// In ar, this message translates to:
  /// **'لا توجد طلبات بعد.'**
  String get leaveNoRequests;

  /// Label for the leave type picker
  ///
  /// In ar, this message translates to:
  /// **'نوع الإجازة'**
  String get leaveType;

  /// How many working days a request was charged
  ///
  /// In ar, this message translates to:
  /// **'{days, plural, zero{لا أيام} one{يوم واحد} two{يومان} few{{days} أيام} many{{days} يومًا} other{{days} يوم}}'**
  String leaveDaysCount(int days);

  /// Label for the date range
  ///
  /// In ar, this message translates to:
  /// **'المدة'**
  String get leaveDates;

  /// Placeholder before a range is picked
  ///
  /// In ar, this message translates to:
  /// **'اختر التواريخ'**
  String get leavePickDates;

  /// Toggle for a half-day request
  ///
  /// In ar, this message translates to:
  /// **'نصف يوم'**
  String get leaveHalfDay;

  /// Label for the free-text reason
  ///
  /// In ar, this message translates to:
  /// **'السبب (اختياري)'**
  String get leaveReason;

  /// Submits the request
  ///
  /// In ar, this message translates to:
  /// **'إرسال الطلب'**
  String get leaveSubmit;

  /// Confirmation after a successful submission
  ///
  /// In ar, this message translates to:
  /// **'أُرسل الطلب.'**
  String get leaveSubmitted;

  /// Generic failure when the reason is unreadable
  ///
  /// In ar, this message translates to:
  /// **'تعذّر إرسال الطلب.'**
  String get leaveSubmitFailed;

  /// Confirmation after cancelling
  ///
  /// In ar, this message translates to:
  /// **'أُلغي الطلب.'**
  String get leaveCancelled;

  /// Title of the cancel dialog
  ///
  /// In ar, this message translates to:
  /// **'إلغاء الطلب'**
  String get leaveCancelTitle;

  /// Label in the cancel dialog
  ///
  /// In ar, this message translates to:
  /// **'سبب الإلغاء (اختياري)'**
  String get leaveCancelReason;

  /// Status chip
  ///
  /// In ar, this message translates to:
  /// **'بانتظار القرار'**
  String get leaveStatusPending;

  /// Status chip
  ///
  /// In ar, this message translates to:
  /// **'موافَق عليه'**
  String get leaveStatusApproved;

  /// Status chip
  ///
  /// In ar, this message translates to:
  /// **'مرفوض'**
  String get leaveStatusRejected;

  /// Status chip
  ///
  /// In ar, this message translates to:
  /// **'ملغى'**
  String get leaveStatusCancelled;

  /// Server refusal: the range is all weekend or holidays
  ///
  /// In ar, this message translates to:
  /// **'المدة المختارة لا تتضمن أيام عمل.'**
  String get leaveNoWorkingDays;

  /// Server refusal: not enough balance
  ///
  /// In ar, this message translates to:
  /// **'رصيدك لا يكفي لهذا الطلب.'**
  String get leaveInsufficientBalance;

  /// Server refusal: no policy matches
  ///
  /// In ar, this message translates to:
  /// **'لا توجد سياسة إجازات مطبَّقة على هذا النوع لحالتك.'**
  String get leaveNoPolicy;

  /// Server refusal: still on probation
  ///
  /// In ar, this message translates to:
  /// **'هذا النوع غير متاح خلال فترة التجربة.'**
  String get leaveOnProbation;

  /// Server refusal: too late to cancel
  ///
  /// In ar, this message translates to:
  /// **'لم يعد بالإمكان إلغاء هذا الطلب.'**
  String get leaveCannotCancel;

  /// Server refusal: payroll period locked
  ///
  /// In ar, this message translates to:
  /// **'فترة الرواتب مقفلة، فلا يمكن تعديل هذا الطلب.'**
  String get leavePayrollLocked;

  /// Title of the open shifts screen
  ///
  /// In ar, this message translates to:
  /// **'مناوبات مفتوحة'**
  String get openShiftsTitle;

  /// Shown when nothing is unassigned
  ///
  /// In ar, this message translates to:
  /// **'لا توجد مناوبات مفتوحة.'**
  String get openShiftsNone;

  /// Home tile that opens the screen
  ///
  /// In ar, this message translates to:
  /// **'مناوبات مفتوحة'**
  String get openShiftsTile;

  /// Subtitle on the home tile
  ///
  /// In ar, this message translates to:
  /// **'{count} بانتظار من يأخذها'**
  String openShiftsCount(int count);

  /// Button that claims an open shift
  ///
  /// In ar, this message translates to:
  /// **'تقدَّم لها'**
  String get claim;

  /// Title of the claim sheet
  ///
  /// In ar, this message translates to:
  /// **'التقدُّم للمناوبة'**
  String get claimTitle;

  /// Optional note sent with a claim
  ///
  /// In ar, this message translates to:
  /// **'ملاحظة للمسؤول (اختياري)'**
  String get claimReason;

  /// Confirmation after claiming
  ///
  /// In ar, this message translates to:
  /// **'انتقل الطلب إلى مسؤولك.'**
  String get claimSent;

  /// Generic failure when the reason is unreadable
  ///
  /// In ar, this message translates to:
  /// **'تعذّر إرسال الطلب.'**
  String get claimFailed;

  /// Chip on a shift this employee already claimed
  ///
  /// In ar, this message translates to:
  /// **'طلبك قيد الدراسة'**
  String get claimPending;

  /// Refusal: the 11-hour rest rule
  ///
  /// In ar, this message translates to:
  /// **'لا تترك هذه المناوبة راحة كافية بينها وبين مناوباتك الأخرى.'**
  String get claimInsufficientRest;

  /// Refusal: already rostered that day
  ///
  /// In ar, this message translates to:
  /// **'عندك مناوبة أخرى في نفس اليوم.'**
  String get claimAlreadyBooked;

  /// Refusal: somebody else took it
  ///
  /// In ar, this message translates to:
  /// **'لم تعد هذه المناوبة مفتوحة.'**
  String get claimNoLongerOpen;

  /// Title of the employee's own attendance screen
  ///
  /// In ar, this message translates to:
  /// **'حضوري'**
  String get myAttendanceTitle;

  /// Home tile that opens it
  ///
  /// In ar, this message translates to:
  /// **'حضوري'**
  String get myAttendanceTile;

  /// Subtitle on the home tile
  ///
  /// In ar, this message translates to:
  /// **'آخر سبعة أيام، وطلب تصحيح'**
  String get myAttendanceSubtitle;

  /// Shown when the week has no records
  ///
  /// In ar, this message translates to:
  /// **'لا توجد أيام مسجَّلة في آخر أسبوع.'**
  String get myAttendanceEmpty;

  /// Opens the correction form for a day
  ///
  /// In ar, this message translates to:
  /// **'اطلب تصحيحًا'**
  String get correctionAsk;

  /// Title of the correction sheet
  ///
  /// In ar, this message translates to:
  /// **'طلب تصحيح'**
  String get correctionTitle;

  /// Label for the kind picker
  ///
  /// In ar, this message translates to:
  /// **'ما الذي يحتاج تصحيحًا'**
  String get correctionKind;

  /// A punch never registered
  ///
  /// In ar, this message translates to:
  /// **'بصمة ناقصة'**
  String get correctionMissingPunch;

  /// A recorded time is wrong
  ///
  /// In ar, this message translates to:
  /// **'وقت مسجَّل خطأ'**
  String get correctionTimeWrong;

  /// Nothing was recorded at all
  ///
  /// In ar, this message translates to:
  /// **'اليوم كله غير مسجَّل'**
  String get correctionWholeDay;

  /// Requested check-in time
  ///
  /// In ar, this message translates to:
  /// **'وقت الحضور'**
  String get correctionCheckIn;

  /// Requested check-out time
  ///
  /// In ar, this message translates to:
  /// **'وقت الانصراف'**
  String get correctionCheckOut;

  /// Shown on a time button that has not been set
  ///
  /// In ar, this message translates to:
  /// **'بلا تغيير'**
  String get correctionUnset;

  /// Required free-text explanation
  ///
  /// In ar, this message translates to:
  /// **'ماذا حصل؟'**
  String get correctionReason;

  /// Submits the correction
  ///
  /// In ar, this message translates to:
  /// **'أرسل الطلب'**
  String get correctionSend;

  /// Confirmation
  ///
  /// In ar, this message translates to:
  /// **'انتقل الطلب إلى مسؤولك.'**
  String get correctionSent;

  /// Generic failure
  ///
  /// In ar, this message translates to:
  /// **'تعذّر إرسال الطلب.'**
  String get correctionFailed;

  /// Neither time was set
  ///
  /// In ar, this message translates to:
  /// **'حدِّد وقت الحضور أو الانصراف.'**
  String get correctionNeedsTime;

  /// Chip on a day with a pending correction
  ///
  /// In ar, this message translates to:
  /// **'تصحيح قيد الدراسة'**
  String get correctionPending;

  /// Title of the overtime screen
  ///
  /// In ar, this message translates to:
  /// **'الوقت الإضافي'**
  String get overtimeTitle;

  /// Home tile that opens it
  ///
  /// In ar, this message translates to:
  /// **'وقت إضافي'**
  String get overtimeTile;

  /// Subtitle on the home tile
  ///
  /// In ar, this message translates to:
  /// **'اطلب ساعات عن يوم عملته'**
  String get overtimeSubtitle;

  /// Shown when nothing has been asked for
  ///
  /// In ar, this message translates to:
  /// **'لا توجد طلبات بعد.'**
  String get overtimeNone;

  /// Opens the form
  ///
  /// In ar, this message translates to:
  /// **'طلب وقت إضافي'**
  String get overtimeNew;

  /// Label for the type picker
  ///
  /// In ar, this message translates to:
  /// **'نوع الوقت الإضافي'**
  String get overtimeKind;

  /// Label for the date
  ///
  /// In ar, this message translates to:
  /// **'اليوم'**
  String get overtimeDate;

  /// Placeholder before a date is picked
  ///
  /// In ar, this message translates to:
  /// **'اختر اليوم'**
  String get overtimePickDate;

  /// Label for the hours field
  ///
  /// In ar, this message translates to:
  /// **'عدد الساعات'**
  String get overtimeHours;

  /// Optional explanation
  ///
  /// In ar, this message translates to:
  /// **'السبب (اختياري)'**
  String get overtimeReason;

  /// Submits the request
  ///
  /// In ar, this message translates to:
  /// **'أرسل الطلب'**
  String get overtimeSend;

  /// Confirmation
  ///
  /// In ar, this message translates to:
  /// **'انتقل الطلب إلى مسؤولك.'**
  String get overtimeSent;

  /// Generic failure
  ///
  /// In ar, this message translates to:
  /// **'تعذّر إرسال الطلب.'**
  String get overtimeFailed;

  /// Refusal: one request per day
  ///
  /// In ar, this message translates to:
  /// **'عندك طلب وقت إضافي عن هذا اليوم.'**
  String get overtimeDuplicate;

  /// Planned overtime
  ///
  /// In ar, this message translates to:
  /// **'مخطَّط له'**
  String get overtimeKindPlanned;

  /// Unplanned overtime
  ///
  /// In ar, this message translates to:
  /// **'غير مخطَّط له'**
  String get overtimeKindUnplanned;

  /// Emergency overtime
  ///
  /// In ar, this message translates to:
  /// **'طارئ'**
  String get overtimeKindEmergency;

  /// Roster-driven overtime
  ///
  /// In ar, this message translates to:
  /// **'من الجدول'**
  String get overtimeKindRoster;

  /// Overtime on a holiday
  ///
  /// In ar, this message translates to:
  /// **'في عطلة'**
  String get overtimeKindHoliday;

  /// Night overtime
  ///
  /// In ar, this message translates to:
  /// **'ليلي'**
  String get overtimeKindNight;

  /// Status chip
  ///
  /// In ar, this message translates to:
  /// **'بانتظار القرار'**
  String get overtimeStatusPending;

  /// Status chip
  ///
  /// In ar, this message translates to:
  /// **'موافَق عليه'**
  String get overtimeStatusApproved;

  /// Status chip
  ///
  /// In ar, this message translates to:
  /// **'مرفوض'**
  String get overtimeStatusRejected;

  /// Status chip: the hours were checked against the day
  ///
  /// In ar, this message translates to:
  /// **'مُعتمَد'**
  String get overtimeStatusValidated;

  /// How many hours an overtime request is for
  ///
  /// In ar, this message translates to:
  /// **'{hours, plural, zero{لا ساعات} one{ساعة واحدة} two{ساعتان} few{{hoursText} ساعات} many{{hoursText} ساعة} other{{hoursText} ساعة}}'**
  String overtimeHoursCount(num hours, String hoursText);

  /// How many hours were confirmed, when that differs from the request
  ///
  /// In ar, this message translates to:
  /// **'المحتسَب: {hours}'**
  String overtimeValidated(String hours);

  /// Heading over the employee's own requests and records
  ///
  /// In ar, this message translates to:
  /// **'طلباتي وسجلّي'**
  String get sectionMine;

  /// Heading over the manager-only rows
  ///
  /// In ar, this message translates to:
  /// **'فريقي'**
  String get sectionTeam;

  /// Home screen tile that opens the staffing pool screen
  ///
  /// In ar, this message translates to:
  /// **'أهلية مجمّع التغطية'**
  String get openPool;

  /// Title of the service break screen
  ///
  /// In ar, this message translates to:
  /// **'انقطاع الخدمة'**
  String get breakTitle;

  /// Shown when the caller manages nobody
  ///
  /// In ar, this message translates to:
  /// **'لا يوجد موظفون تحت إدارتك.'**
  String get breakNoTeam;

  /// Employee picker label
  ///
  /// In ar, this message translates to:
  /// **'الموظف'**
  String get breakEmployee;

  /// Heading above existing breaks
  ///
  /// In ar, this message translates to:
  /// **'انقطاعات مسجَّلة'**
  String get breakExisting;

  /// Shown when the employee has no breaks on record
  ///
  /// In ar, this message translates to:
  /// **'لا انقطاعات مسجَّلة لهذا الموظف.'**
  String get breakNone;

  /// Heading of the record form
  ///
  /// In ar, this message translates to:
  /// **'تسجيل انقطاع جديد'**
  String get breakRecordHeading;

  /// Break start date
  ///
  /// In ar, this message translates to:
  /// **'من'**
  String get breakFrom;

  /// Break end date
  ///
  /// In ar, this message translates to:
  /// **'إلى'**
  String get breakTo;

  /// Free-text reason for the break
  ///
  /// In ar, this message translates to:
  /// **'السبب'**
  String get breakReason;

  /// Preset that interrupts all four calculations
  ///
  /// In ar, this message translates to:
  /// **'إعادة تعيين'**
  String get breakPresetRehire;

  /// Preset for approved unpaid leave
  ///
  /// In ar, this message translates to:
  /// **'إجازة بدون راتب'**
  String get breakPresetUnpaidLeave;

  /// Preset for an external secondment
  ///
  /// In ar, this message translates to:
  /// **'انتداب'**
  String get breakPresetSecondment;

  /// Name of the seniority calculation
  ///
  /// In ar, this message translates to:
  /// **'الأقدمية'**
  String get breakSeniority;

  /// Name of the leave accrual calculation
  ///
  /// In ar, this message translates to:
  /// **'رصيد الإجازات'**
  String get breakLeave;

  /// Name of the benefits calculation
  ///
  /// In ar, this message translates to:
  /// **'المزايا'**
  String get breakBenefits;

  /// Name of the end-of-service gratuity calculation
  ///
  /// In ar, this message translates to:
  /// **'مكافأة نهاية الخدمة'**
  String get breakEndOfService;

  /// Marks the one flag a calculator actually reads
  ///
  /// In ar, this message translates to:
  /// **'يُطبَّق فعليًا على حساب المكافأة اليوم.'**
  String get breakEffectLive;

  /// Marks the flags that are stored but not yet consumed
  ///
  /// In ar, this message translates to:
  /// **'يُسجَّل فقط — لا حساب يقرأه بعد.'**
  String get breakEffectRecorded;

  /// Live summary of what the toggles exclude
  ///
  /// In ar, this message translates to:
  /// **'يُستثنى {days} يومًا من: {list}'**
  String breakCuts(String days, String list);

  /// Warns the user to check the policy
  ///
  /// In ar, this message translates to:
  /// **'الحسابات الأخرى تبقى كما هي — تحقّق أن هذا ما تقوله السياسة.'**
  String get breakCutsBody;

  /// Summary when no flag is set
  ///
  /// In ar, this message translates to:
  /// **'لا يقطع شيئًا'**
  String get breakCutsNothing;

  /// Explains a break with no flags set
  ///
  /// In ar, this message translates to:
  /// **'الانقطاع يُسجَّل للأثر التاريخي فقط، ولا يُخرِج أي يوم من أي حساب.'**
  String get breakCutsNothingBody;

  /// Submit button
  ///
  /// In ar, this message translates to:
  /// **'تسجيل الانقطاع'**
  String get breakRecord;

  /// Title of the confirmation dialog
  ///
  /// In ar, this message translates to:
  /// **'تأكيد التسجيل'**
  String get breakConfirmTitle;

  /// Says what confirming will do and that it cannot be undone
  ///
  /// In ar, this message translates to:
  /// **'سيُسجَّل انقطاع {days} يومًا لـ{name}. لا يمكن حذفه بعد التسجيل، ويمكن إغلاقه فقط.'**
  String breakConfirmBody(String name, int days);

  /// Confirmation after recording
  ///
  /// In ar, this message translates to:
  /// **'سُجِّل الانقطاع.'**
  String get breakRecorded;

  /// Shown when recording fails
  ///
  /// In ar, this message translates to:
  /// **'تعذّر تسجيل الانقطاع.'**
  String get breakFailed;

  /// Home screen tile that opens the service break screen
  ///
  /// In ar, this message translates to:
  /// **'انقطاع الخدمة'**
  String get openBreaks;

  /// Bottom navigation label for the home screen
  ///
  /// In ar, this message translates to:
  /// **'الرئيسية'**
  String get navHome;

  /// Bottom navigation label for my scheduling preferences
  ///
  /// In ar, this message translates to:
  /// **'تفضيلاتي'**
  String get navPreferences;

  /// Bottom navigation label for the approvals queue
  ///
  /// In ar, this message translates to:
  /// **'الموافقات'**
  String get navApprovals;

  /// Bottom navigation label for the team's preferences
  ///
  /// In ar, this message translates to:
  /// **'فريقي'**
  String get navTeam;

  /// Bottom navigation label for staffing pool eligibility
  ///
  /// In ar, this message translates to:
  /// **'التغطية'**
  String get navPool;

  /// Title of the team attendance screen
  ///
  /// In ar, this message translates to:
  /// **'حضور فريقي'**
  String get attendanceTitle;

  /// Says how far back the screen looks
  ///
  /// In ar, this message translates to:
  /// **'آخر {days} أيام'**
  String attendanceWindow(int days);

  /// Toggle that asks the API for exception days only
  ///
  /// In ar, this message translates to:
  /// **'الاستثناءات فقط (حسب تعريف النظام)'**
  String get attendanceExceptionsOnly;

  /// Empty state of the attendance list
  ///
  /// In ar, this message translates to:
  /// **'لا سجلّات حضور في هذه الفترة.'**
  String get attendanceNone;

  /// Empty state when filtering to exceptions
  ///
  /// In ar, this message translates to:
  /// **'لا استثناءات في هذه الفترة.'**
  String get attendanceNoExceptions;

  /// Shown when a day has neither punch
  ///
  /// In ar, this message translates to:
  /// **'لا بصمات'**
  String get attendanceNoPunches;

  /// Hours actually worked
  ///
  /// In ar, this message translates to:
  /// **'عمل {hours} ساعة'**
  String attendanceWorked(String hours);

  /// Hours the shift required
  ///
  /// In ar, this message translates to:
  /// **'المطلوب {hours} ساعة'**
  String attendanceRequired(String hours);

  /// Minutes late past the grace period
  ///
  /// In ar, this message translates to:
  /// **'تأخّر {minutes} دقيقة'**
  String attendanceLate(int minutes);

  /// Minutes left early
  ///
  /// In ar, this message translates to:
  /// **'انصراف مبكر {minutes} دقيقة'**
  String attendanceEarly(int minutes);

  /// Overtime hours
  ///
  /// In ar, this message translates to:
  /// **'إضافي {hours} ساعة'**
  String attendanceOvertime(String hours);

  /// The day could not be closed
  ///
  /// In ar, this message translates to:
  /// **'بصمة ناقصة'**
  String get attendanceMissingPunch;

  /// Recorded as absent
  ///
  /// In ar, this message translates to:
  /// **'غياب'**
  String get attendanceAbsent;

  /// The day falls on approved leave
  ///
  /// In ar, this message translates to:
  /// **'إجازة معتمدة'**
  String get attendanceOnLeave;

  /// Bottom navigation label for team attendance
  ///
  /// In ar, this message translates to:
  /// **'الحضور'**
  String get navAttendance;

  /// Title of the employee file screen
  ///
  /// In ar, this message translates to:
  /// **'ملف الموظف'**
  String get employeeTitle;

  /// Shown when the caller manages nobody
  ///
  /// In ar, this message translates to:
  /// **'لا يوجد موظفون تحت إدارتك.'**
  String get employeeNoTeam;

  /// Hire date in the header
  ///
  /// In ar, this message translates to:
  /// **'المباشرة {date}'**
  String employeeStarts(String date);

  /// Status chip for an active employee
  ///
  /// In ar, this message translates to:
  /// **'نشط'**
  String get employeeActive;

  /// Status chip for an employee not yet activated
  ///
  /// In ar, this message translates to:
  /// **'غير نشط'**
  String get employeeInactive;

  /// Headline when onboarding blocks activation
  ///
  /// In ar, this message translates to:
  /// **'التنشيط ممنوع'**
  String get employeeActivationBlocked;

  /// Says the block also stops the scheduled activation job
  ///
  /// In ar, this message translates to:
  /// **'المنع يسري على التنشيط اليدوي وعلى المهمة المجدولة التي تُنشّط موظفي ما قبل التعيين عند تاريخ المباشرة.'**
  String get employeeActivationBlockedScope;

  /// Onboarding section heading
  ///
  /// In ar, this message translates to:
  /// **'التهيئة'**
  String get employeeOnboarding;

  /// Says a skipped mandatory task satisfies the gate silently
  ///
  /// In ar, this message translates to:
  /// **'المهمة المُتخطّاة تُعدّ منجَزة عند بوابة التنشيط، ولا يُسجَّل من قرّر تخطّيها.'**
  String get employeeSkippedCounts;

  /// Completed onboarding task
  ///
  /// In ar, this message translates to:
  /// **'منجَزة'**
  String get taskDone;

  /// Skipped onboarding task
  ///
  /// In ar, this message translates to:
  /// **'مُتخطّاة'**
  String get taskSkipped;

  /// A mandatory task still open
  ///
  /// In ar, this message translates to:
  /// **'إلزامية · معلَّقة'**
  String get taskMandatoryPending;

  /// An optional task still open
  ///
  /// In ar, this message translates to:
  /// **'معلَّقة'**
  String get taskPending;

  /// Credentials section heading
  ///
  /// In ar, this message translates to:
  /// **'الاعتمادات'**
  String get employeeCredentials;

  /// Empty credentials state
  ///
  /// In ar, this message translates to:
  /// **'لا اعتمادات مسجَّلة.'**
  String get employeeNoCredentials;

  /// A credential with no expiry date
  ///
  /// In ar, this message translates to:
  /// **'بلا انتهاء'**
  String get employeeNoExpiry;

  /// A credential past its expiry
  ///
  /// In ar, this message translates to:
  /// **'منتهٍ'**
  String get employeeExpired;

  /// A credential expiring soon
  ///
  /// In ar, this message translates to:
  /// **'بعد {days} يومًا'**
  String employeeExpiresInDays(int days);

  /// Service breaks row
  ///
  /// In ar, this message translates to:
  /// **'انقطاعات الخدمة'**
  String get employeeServiceBreaks;

  /// How many breaks are on record
  ///
  /// In ar, this message translates to:
  /// **'{count} انقطاع'**
  String employeeBreakCount(int count);

  /// Bottom navigation label for employee files
  ///
  /// In ar, this message translates to:
  /// **'الملفات'**
  String get navEmployee;

  /// Home screen tile that opens an employee file
  ///
  /// In ar, this message translates to:
  /// **'ملف الموظف'**
  String get openEmployee;

  /// Heading of the preferred shift picker
  ///
  /// In ar, this message translates to:
  /// **'المناوبة المفضَّلة'**
  String get preferredShiftTitle;

  /// Heading of the preferred department picker
  ///
  /// In ar, this message translates to:
  /// **'القسم المفضَّل'**
  String get preferredDepartmentTitle;

  /// The option that clears a picker
  ///
  /// In ar, this message translates to:
  /// **'لا تفضيل'**
  String get noPreference;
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
