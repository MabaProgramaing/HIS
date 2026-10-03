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

  @override
  String get preferencesTitle => 'تفضيلات الجدولة';

  @override
  String get preferencesNotSubmitted => 'لم تُرسل';

  @override
  String get preferencesOnFile => 'مُرسَلة';

  @override
  String get unavailableDaysTitle => 'أيام لا أستطيع العمل فيها';

  @override
  String get unavailableDaysHint => 'اضغط اليوم لتحديده';

  @override
  String get unavailableLegend => 'غير متاح';

  @override
  String get preferredDaysOffTitle => 'أيام الراحة المفضَّلة';

  @override
  String get preferredDaysOffHint => 'تتكرّر كل أسبوع، وليست تواريخ بعينها.';

  @override
  String preferencesSummary(int unavailable, int daysOff) {
    return '$unavailable يوم غير متاح · $daysOff يوم راحة مفضَّل';
  }

  @override
  String get preferencesNotAnApproval =>
      'التفضيل ليس موافقة: المخطِّط يراه وهو يوزّع المناوبات، والتغطية تبقى قرارها. الإجازة المعتمدة تُطلب من طلباتي لا من هنا.';

  @override
  String get submitPreferences => 'إرسال التفضيلات';

  @override
  String get preferencesSubmitted => 'أُرسلت تفضيلاتك.';

  @override
  String get preferencesSubmitFailed => 'تعذّر إرسال التفضيلات.';

  @override
  String get openPreferences => 'تفضيلات جدولتي';

  @override
  String get weekdayMon => 'الإثنين';

  @override
  String get weekdayTue => 'الثلاثاء';

  @override
  String get weekdayWed => 'الأربعاء';

  @override
  String get weekdayThu => 'الخميس';

  @override
  String get weekdayFri => 'الجمعة';

  @override
  String get weekdaySat => 'السبت';

  @override
  String get weekdaySun => 'الأحد';

  @override
  String get loadFailedOffline =>
      'تعذّر الوصول إلى الخادم. تحقّق من اتصالك ثم أعد المحاولة.';

  @override
  String loadFailedServer(int status) {
    return 'الخادم ردّ بخطأ ($status). حاول مرة أخرى.';
  }

  @override
  String get teamPreferencesTitle => 'تفضيلات فريقي';

  @override
  String get teamPreferencesEmpty => 'لا يوجد فريق مرتبط بجدول منشور.';

  @override
  String get openTeamPreferences => 'تفضيلات فريقي';

  @override
  String get approvalsTitle => 'موافقات فريقي';

  @override
  String get approvalsAll => 'الكل';

  @override
  String get approvalsLeave => 'إجازات';

  @override
  String get approvalsAttendance => 'حضور';

  @override
  String get approvalsOvertime => 'وقت إضافي';

  @override
  String get approvalsShiftSwap => 'تبديل مناوبات';

  @override
  String get swapTypeSwap => 'تبديل مناوبة';

  @override
  String get swapTypeOffer => 'إهداء مناوبة';

  @override
  String get swapTypePickup => 'التقاط مناوبة';

  @override
  String swapWith(String name, String shift) {
    return 'مع $name — $shift';
  }

  @override
  String swapTo(String name) {
    return 'إلى $name';
  }

  @override
  String approvalsWaiting(int count) {
    return '$count طلبًا في انتظارك';
  }

  @override
  String get approvalsNone => 'لا شيء في انتظار قرارك.';

  @override
  String get approvalsTeamOnly => 'هذه الشاشة تعرض طلبات فريقك فقط.';

  @override
  String get approve => 'موافقة';

  @override
  String get reject => 'رفض';

  @override
  String get cancel => 'إلغاء';

  @override
  String get rejectReasonTitle => 'سبب الرفض';

  @override
  String get rejectReasonHint => 'اكتب سببًا يفهمه الموظف';

  @override
  String approvalApproved(String name) {
    return 'تمت الموافقة على طلب $name.';
  }

  @override
  String approvalRejected(String name) {
    return 'رُفض طلب $name.';
  }

  @override
  String get approvalFailed => 'تعذّر تنفيذ القرار.';

  @override
  String get waitedToday => 'اليوم';

  @override
  String waitedDays(int days) {
    return 'منذ $days يومًا';
  }

  @override
  String get openApprovals => 'موافقات فريقي';

  @override
  String get poolTitle => 'مجمّع التغطية';

  @override
  String get poolNone => 'لا يوجد مجمّع تغطية نشط.';

  @override
  String get poolNoDepartments => 'لم تُحدَّد أقسام مؤهَّلة لهذا المجمّع.';

  @override
  String poolMembers(int count) {
    return '$count عضوًا';
  }

  @override
  String poolDepartments(int count) {
    return '$count أقسام مؤهَّلة';
  }

  @override
  String poolPassing(String department) {
    return 'يجتازون الفحص لـ$department';
  }

  @override
  String get poolAllPass => 'كل الأعضاء المعروضين مؤهَّلون.';

  @override
  String get poolBlockedShown => 'الباقون ظاهرون بسبب المنع، لا مخفيّون.';

  @override
  String get poolEligible => 'مؤهَّل';

  @override
  String get poolBlocked => 'غير مؤهَّل';

  @override
  String get poolWarned => 'مؤهَّل بتحذير';

  @override
  String poolGapCredential(String requirement) {
    return 'اعتماد مفقود أو منتهي الصلاحية: $requirement';
  }

  @override
  String poolGapCompetency(String requirement) {
    return 'كفاءة مفقودة أو منتهية الصلاحية: $requirement';
  }

  @override
  String poolWarnedCount(int count) {
    return '$count منهم تسقط أهليتهم خلال شهر.';
  }

  @override
  String poolWarningCredential(String requirement, int days) {
    String _temp0 = intl.Intl.pluralLogic(
      days,
      locale: localeName,
      other: 'بعد $days يوم',
      many: 'بعد $days يوماً',
      few: 'بعد $days أيام',
      two: 'بعد يومين',
      one: 'غداً',
      zero: 'اليوم',
    );
    return 'تنتهي صلاحية $requirement $_temp0 — وبعدها تسقط الأهلية في كل قسم يطلبها.';
  }

  @override
  String poolWarningCompetency(String requirement, int days) {
    String _temp0 = intl.Intl.pluralLogic(
      days,
      locale: localeName,
      other: 'بعد $days يوم',
      many: 'بعد $days يوماً',
      few: 'بعد $days أيام',
      two: 'بعد يومين',
      one: 'غداً',
      zero: 'اليوم',
    );
    return 'تنتهي صلاحية $requirement $_temp0 — وبعدها تسقط الأهلية في هذا القسم.';
  }

  @override
  String get leaveTitle => 'إجازاتي';

  @override
  String get leaveNew => 'طلب إجازة';

  @override
  String get leaveNoRequests => 'لا توجد طلبات بعد.';

  @override
  String get leaveType => 'نوع الإجازة';

  @override
  String leaveDaysCount(int days) {
    String _temp0 = intl.Intl.pluralLogic(
      days,
      locale: localeName,
      other: '$days يوم',
      many: '$days يومًا',
      few: '$days أيام',
      two: 'يومان',
      one: 'يوم واحد',
      zero: 'لا أيام',
    );
    return '$_temp0';
  }

  @override
  String get leaveDates => 'المدة';

  @override
  String get leavePickDates => 'اختر التواريخ';

  @override
  String get leaveHalfDay => 'نصف يوم';

  @override
  String get leaveReason => 'السبب (اختياري)';

  @override
  String get leaveSubmit => 'إرسال الطلب';

  @override
  String get leaveSubmitted => 'أُرسل الطلب.';

  @override
  String get leaveSubmitFailed => 'تعذّر إرسال الطلب.';

  @override
  String get leaveCancelled => 'أُلغي الطلب.';

  @override
  String get leaveCancelTitle => 'إلغاء الطلب';

  @override
  String get leaveCancelReason => 'سبب الإلغاء (اختياري)';

  @override
  String get leaveStatusPending => 'بانتظار القرار';

  @override
  String get leaveStatusApproved => 'موافَق عليه';

  @override
  String get leaveStatusRejected => 'مرفوض';

  @override
  String get leaveStatusCancelled => 'ملغى';

  @override
  String get leaveNoWorkingDays => 'المدة المختارة لا تتضمن أيام عمل.';

  @override
  String get leaveInsufficientBalance => 'رصيدك لا يكفي لهذا الطلب.';

  @override
  String get leaveNoPolicy =>
      'لا توجد سياسة إجازات مطبَّقة على هذا النوع لحالتك.';

  @override
  String get leaveOnProbation => 'هذا النوع غير متاح خلال فترة التجربة.';

  @override
  String get leaveCannotCancel => 'لم يعد بالإمكان إلغاء هذا الطلب.';

  @override
  String get leavePayrollLocked =>
      'فترة الرواتب مقفلة، فلا يمكن تعديل هذا الطلب.';

  @override
  String get openShiftsTitle => 'مناوبات مفتوحة';

  @override
  String get openShiftsNone => 'لا توجد مناوبات مفتوحة.';

  @override
  String get openShiftsTile => 'مناوبات مفتوحة';

  @override
  String openShiftsCount(int count) {
    return '$count بانتظار من يأخذها';
  }

  @override
  String get claim => 'تقدَّم لها';

  @override
  String get claimTitle => 'التقدُّم للمناوبة';

  @override
  String get claimReason => 'ملاحظة للمسؤول (اختياري)';

  @override
  String get claimSent => 'انتقل الطلب إلى مسؤولك.';

  @override
  String get claimFailed => 'تعذّر إرسال الطلب.';

  @override
  String get claimPending => 'طلبك قيد الدراسة';

  @override
  String get claimInsufficientRest =>
      'لا تترك هذه المناوبة راحة كافية بينها وبين مناوباتك الأخرى.';

  @override
  String get claimAlreadyBooked => 'عندك مناوبة أخرى في نفس اليوم.';

  @override
  String get claimNoLongerOpen => 'لم تعد هذه المناوبة مفتوحة.';

  @override
  String get myAttendanceTitle => 'حضوري';

  @override
  String get myAttendanceTile => 'حضوري';

  @override
  String get myAttendanceSubtitle => 'آخر سبعة أيام، وطلب تصحيح';

  @override
  String get myAttendanceEmpty => 'لا توجد أيام مسجَّلة في آخر أسبوع.';

  @override
  String get correctionAsk => 'اطلب تصحيحًا';

  @override
  String get correctionTitle => 'طلب تصحيح';

  @override
  String get correctionKind => 'ما الذي يحتاج تصحيحًا';

  @override
  String get correctionMissingPunch => 'بصمة ناقصة';

  @override
  String get correctionTimeWrong => 'وقت مسجَّل خطأ';

  @override
  String get correctionWholeDay => 'اليوم كله غير مسجَّل';

  @override
  String get correctionCheckIn => 'وقت الحضور';

  @override
  String get correctionCheckOut => 'وقت الانصراف';

  @override
  String get correctionUnset => 'بلا تغيير';

  @override
  String get correctionReason => 'ماذا حصل؟';

  @override
  String get correctionSend => 'أرسل الطلب';

  @override
  String get correctionSent => 'انتقل الطلب إلى مسؤولك.';

  @override
  String get correctionFailed => 'تعذّر إرسال الطلب.';

  @override
  String get correctionNeedsTime => 'حدِّد وقت الحضور أو الانصراف.';

  @override
  String get correctionPending => 'تصحيح قيد الدراسة';

  @override
  String get overtimeTitle => 'الوقت الإضافي';

  @override
  String get overtimeTile => 'وقت إضافي';

  @override
  String get overtimeSubtitle => 'اطلب ساعات عن يوم عملته';

  @override
  String get overtimeNone => 'لا توجد طلبات بعد.';

  @override
  String get overtimeNew => 'طلب وقت إضافي';

  @override
  String get overtimeKind => 'نوع الوقت الإضافي';

  @override
  String get overtimeDate => 'اليوم';

  @override
  String get overtimePickDate => 'اختر اليوم';

  @override
  String get overtimeHours => 'عدد الساعات';

  @override
  String get overtimeReason => 'السبب (اختياري)';

  @override
  String get overtimeSend => 'أرسل الطلب';

  @override
  String get overtimeSent => 'انتقل الطلب إلى مسؤولك.';

  @override
  String get overtimeFailed => 'تعذّر إرسال الطلب.';

  @override
  String get overtimeDuplicate => 'عندك طلب وقت إضافي عن هذا اليوم.';

  @override
  String get overtimeKindPlanned => 'مخطَّط له';

  @override
  String get overtimeKindUnplanned => 'غير مخطَّط له';

  @override
  String get overtimeKindEmergency => 'طارئ';

  @override
  String get overtimeKindRoster => 'من الجدول';

  @override
  String get overtimeKindHoliday => 'في عطلة';

  @override
  String get overtimeKindNight => 'ليلي';

  @override
  String get overtimeStatusPending => 'بانتظار القرار';

  @override
  String get overtimeStatusApproved => 'موافَق عليه';

  @override
  String get overtimeStatusRejected => 'مرفوض';

  @override
  String get overtimeStatusValidated => 'مُعتمَد';

  @override
  String overtimeHoursCount(num hours, String hoursText) {
    String _temp0 = intl.Intl.pluralLogic(
      hours,
      locale: localeName,
      other: '$hoursText ساعة',
      many: '$hoursText ساعة',
      few: '$hoursText ساعات',
      two: 'ساعتان',
      one: 'ساعة واحدة',
      zero: 'لا ساعات',
    );
    return '$_temp0';
  }

  @override
  String overtimeValidated(String hours) {
    return 'المحتسَب: $hours';
  }

  @override
  String get sectionMine => 'طلباتي وسجلّي';

  @override
  String get sectionTeam => 'فريقي';

  @override
  String get openPool => 'أهلية مجمّع التغطية';

  @override
  String get breakTitle => 'انقطاع الخدمة';

  @override
  String get breakNoTeam => 'لا يوجد موظفون تحت إدارتك.';

  @override
  String get breakEmployee => 'الموظف';

  @override
  String get breakExisting => 'انقطاعات مسجَّلة';

  @override
  String get breakNone => 'لا انقطاعات مسجَّلة لهذا الموظف.';

  @override
  String get breakRecordHeading => 'تسجيل انقطاع جديد';

  @override
  String get breakFrom => 'من';

  @override
  String get breakTo => 'إلى';

  @override
  String get breakReason => 'السبب';

  @override
  String get breakPresetRehire => 'إعادة تعيين';

  @override
  String get breakPresetUnpaidLeave => 'إجازة بدون راتب';

  @override
  String get breakPresetSecondment => 'انتداب';

  @override
  String get breakSeniority => 'الأقدمية';

  @override
  String get breakLeave => 'رصيد الإجازات';

  @override
  String get breakBenefits => 'المزايا';

  @override
  String get breakEndOfService => 'مكافأة نهاية الخدمة';

  @override
  String get breakEffectLive => 'يُطبَّق فعليًا على حساب المكافأة اليوم.';

  @override
  String get breakEffectRecorded => 'يُسجَّل فقط — لا حساب يقرأه بعد.';

  @override
  String breakCuts(String days, String list) {
    return 'يُستثنى $days يومًا من: $list';
  }

  @override
  String get breakCutsBody =>
      'الحسابات الأخرى تبقى كما هي — تحقّق أن هذا ما تقوله السياسة.';

  @override
  String get breakCutsNothing => 'لا يقطع شيئًا';

  @override
  String get breakCutsNothingBody =>
      'الانقطاع يُسجَّل للأثر التاريخي فقط، ولا يُخرِج أي يوم من أي حساب.';

  @override
  String get breakRecord => 'تسجيل الانقطاع';

  @override
  String get breakConfirmTitle => 'تأكيد التسجيل';

  @override
  String breakConfirmBody(String name, int days) {
    return 'سيُسجَّل انقطاع $days يومًا لـ$name. لا يمكن حذفه بعد التسجيل، ويمكن إغلاقه فقط.';
  }

  @override
  String get breakRecorded => 'سُجِّل الانقطاع.';

  @override
  String get breakFailed => 'تعذّر تسجيل الانقطاع.';

  @override
  String get openBreaks => 'انقطاع الخدمة';

  @override
  String get navHome => 'الرئيسية';

  @override
  String get navPreferences => 'تفضيلاتي';

  @override
  String get navApprovals => 'الموافقات';

  @override
  String get navTeam => 'فريقي';

  @override
  String get navPool => 'التغطية';

  @override
  String get attendanceTitle => 'حضور فريقي';

  @override
  String attendanceWindow(int days) {
    return 'آخر $days أيام';
  }

  @override
  String get attendanceExceptionsOnly => 'الاستثناءات فقط (حسب تعريف النظام)';

  @override
  String get attendanceNone => 'لا سجلّات حضور في هذه الفترة.';

  @override
  String get attendanceNoExceptions => 'لا استثناءات في هذه الفترة.';

  @override
  String get attendanceNoPunches => 'لا بصمات';

  @override
  String attendanceWorked(String hours) {
    return 'عمل $hours ساعة';
  }

  @override
  String attendanceRequired(String hours) {
    return 'المطلوب $hours ساعة';
  }

  @override
  String attendanceLate(int minutes) {
    return 'تأخّر $minutes دقيقة';
  }

  @override
  String attendanceEarly(int minutes) {
    return 'انصراف مبكر $minutes دقيقة';
  }

  @override
  String attendanceOvertime(String hours) {
    return 'إضافي $hours ساعة';
  }

  @override
  String get attendanceMissingPunch => 'بصمة ناقصة';

  @override
  String get attendanceAbsent => 'غياب';

  @override
  String get attendanceOnLeave => 'إجازة معتمدة';

  @override
  String get navAttendance => 'الحضور';

  @override
  String get employeeTitle => 'ملف الموظف';

  @override
  String get employeeNoTeam => 'لا يوجد موظفون تحت إدارتك.';

  @override
  String employeeStarts(String date) {
    return 'المباشرة $date';
  }

  @override
  String get employeeActive => 'نشط';

  @override
  String get employeeInactive => 'غير نشط';

  @override
  String get employeeActivationBlocked => 'التنشيط ممنوع';

  @override
  String get employeeActivationBlockedScope =>
      'المنع يسري على التنشيط اليدوي وعلى المهمة المجدولة التي تُنشّط موظفي ما قبل التعيين عند تاريخ المباشرة.';

  @override
  String get employeeOnboarding => 'التهيئة';

  @override
  String get employeeSkippedCounts =>
      'المهمة المُتخطّاة تُعدّ منجَزة عند بوابة التنشيط، ولا يُسجَّل من قرّر تخطّيها.';

  @override
  String get taskDone => 'منجَزة';

  @override
  String get taskSkipped => 'مُتخطّاة';

  @override
  String get taskMandatoryPending => 'إلزامية · معلَّقة';

  @override
  String get taskPending => 'معلَّقة';

  @override
  String get employeeCredentials => 'الاعتمادات';

  @override
  String get employeeNoCredentials => 'لا اعتمادات مسجَّلة.';

  @override
  String get employeeNoExpiry => 'بلا انتهاء';

  @override
  String get employeeExpired => 'منتهٍ';

  @override
  String employeeExpiresInDays(int days) {
    return 'بعد $days يومًا';
  }

  @override
  String get employeeServiceBreaks => 'انقطاعات الخدمة';

  @override
  String employeeBreakCount(int count) {
    return '$count انقطاع';
  }

  @override
  String get navEmployee => 'الملفات';

  @override
  String get openEmployee => 'ملف الموظف';

  @override
  String get preferredShiftTitle => 'المناوبة المفضَّلة';

  @override
  String get preferredDepartmentTitle => 'القسم المفضَّل';

  @override
  String get noPreference => 'لا تفضيل';
}
