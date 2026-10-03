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

  @override
  String get preferencesTitle => 'Scheduling preferences';

  @override
  String get preferencesNotSubmitted => 'Not submitted';

  @override
  String get preferencesOnFile => 'On file';

  @override
  String get unavailableDaysTitle => 'Days I cannot work';

  @override
  String get unavailableDaysHint => 'Tap a day to mark it';

  @override
  String get unavailableLegend => 'Unavailable';

  @override
  String get preferredDaysOffTitle => 'Preferred days off';

  @override
  String get preferredDaysOffHint =>
      'These repeat every week; they are not particular dates.';

  @override
  String preferencesSummary(int unavailable, int daysOff) {
    return '$unavailable unavailable · $daysOff preferred off';
  }

  @override
  String get preferencesNotAnApproval =>
      'A preference is not an approval: the planner sees it while building the roster, and coverage still decides. Approved leave is requested from My requests, not here.';

  @override
  String get submitPreferences => 'Submit preferences';

  @override
  String get preferencesSubmitted => 'Your preferences were submitted.';

  @override
  String get preferencesSubmitFailed => 'Could not submit your preferences.';

  @override
  String get openPreferences => 'My scheduling preferences';

  @override
  String get weekdayMon => 'Mon';

  @override
  String get weekdayTue => 'Tue';

  @override
  String get weekdayWed => 'Wed';

  @override
  String get weekdayThu => 'Thu';

  @override
  String get weekdayFri => 'Fri';

  @override
  String get weekdaySat => 'Sat';

  @override
  String get weekdaySun => 'Sun';

  @override
  String get loadFailedOffline =>
      'Could not reach the server. Check your connection and try again.';

  @override
  String loadFailedServer(int status) {
    return 'The server answered with an error ($status). Try again.';
  }

  @override
  String get teamPreferencesTitle => 'My team\'s preferences';

  @override
  String get teamPreferencesEmpty => 'No team on a published roster.';

  @override
  String get openTeamPreferences => 'My team\'s preferences';

  @override
  String get approvalsTitle => 'Team approvals';

  @override
  String get approvalsAll => 'All';

  @override
  String get approvalsLeave => 'Leave';

  @override
  String get approvalsAttendance => 'Attendance';

  @override
  String get approvalsOvertime => 'Overtime';

  @override
  String get approvalsShiftSwap => 'Shift swaps';

  @override
  String get swapTypeSwap => 'Shift swap';

  @override
  String get swapTypeOffer => 'Shift handover';

  @override
  String get swapTypePickup => 'Open shift claim';

  @override
  String swapWith(String name, String shift) {
    return 'with $name — $shift';
  }

  @override
  String swapTo(String name) {
    return 'to $name';
  }

  @override
  String approvalsWaiting(int count) {
    return '$count waiting on you';
  }

  @override
  String get approvalsNone => 'Nothing is waiting on you.';

  @override
  String get approvalsTeamOnly =>
      'This screen shows your team\'s requests only.';

  @override
  String get approve => 'Approve';

  @override
  String get reject => 'Reject';

  @override
  String get cancel => 'Cancel';

  @override
  String get rejectReasonTitle => 'Reason for rejecting';

  @override
  String get rejectReasonHint => 'Write something the employee can act on';

  @override
  String approvalApproved(String name) {
    return 'Approved $name\'s request.';
  }

  @override
  String approvalRejected(String name) {
    return 'Rejected $name\'s request.';
  }

  @override
  String get approvalFailed => 'Could not record the decision.';

  @override
  String get waitedToday => 'Today';

  @override
  String waitedDays(int days) {
    return '$days days ago';
  }

  @override
  String get openApprovals => 'Team approvals';

  @override
  String get poolTitle => 'Staffing pool';

  @override
  String get poolNone => 'No active staffing pool.';

  @override
  String get poolNoDepartments =>
      'This pool has no eligible departments configured.';

  @override
  String poolMembers(int count) {
    return '$count members';
  }

  @override
  String poolDepartments(int count) {
    return '$count eligible departments';
  }

  @override
  String poolPassing(String department) {
    return 'pass the check for $department';
  }

  @override
  String get poolAllPass => 'Every member listed is eligible.';

  @override
  String get poolBlockedShown =>
      'The rest are listed because they are blocked, not hidden.';

  @override
  String get poolEligible => 'Eligible';

  @override
  String get poolBlocked => 'Not eligible';

  @override
  String get poolWarned => 'Eligible, with a warning';

  @override
  String poolGapCredential(String requirement) {
    return 'Missing or expired credential: $requirement';
  }

  @override
  String poolGapCompetency(String requirement) {
    return 'Missing or expired competency: $requirement';
  }

  @override
  String poolWarnedCount(int count) {
    return '$count of them lose eligibility within the month.';
  }

  @override
  String poolWarningCredential(String requirement, int days) {
    String _temp0 = intl.Intl.pluralLogic(
      days,
      locale: localeName,
      other: 'in $days days',
      one: 'tomorrow',
      zero: 'today',
    );
    return '$requirement expires $_temp0 — eligibility drops in every department that requires it.';
  }

  @override
  String poolWarningCompetency(String requirement, int days) {
    String _temp0 = intl.Intl.pluralLogic(
      days,
      locale: localeName,
      other: 'in $days days',
      one: 'tomorrow',
      zero: 'today',
    );
    return '$requirement expires $_temp0 — eligibility drops in this department.';
  }

  @override
  String get leaveTitle => 'My leave';

  @override
  String get leaveNew => 'Request leave';

  @override
  String get leaveNoRequests => 'No requests yet.';

  @override
  String get leaveType => 'Leave type';

  @override
  String leaveDaysCount(int days) {
    return '$days days';
  }

  @override
  String get leaveDates => 'Dates';

  @override
  String get leavePickDates => 'Pick the dates';

  @override
  String get leaveHalfDay => 'Half day';

  @override
  String get leaveReason => 'Reason (optional)';

  @override
  String get leaveSubmit => 'Send request';

  @override
  String get leaveSubmitted => 'Request sent.';

  @override
  String get leaveSubmitFailed => 'Could not send the request.';

  @override
  String get leaveCancelled => 'Request cancelled.';

  @override
  String get leaveCancelTitle => 'Cancel request';

  @override
  String get leaveCancelReason => 'Reason for cancelling (optional)';

  @override
  String get leaveStatusPending => 'Awaiting a decision';

  @override
  String get leaveStatusApproved => 'Approved';

  @override
  String get leaveStatusRejected => 'Rejected';

  @override
  String get leaveStatusCancelled => 'Cancelled';

  @override
  String get leaveNoWorkingDays =>
      'The dates you picked contain no working days.';

  @override
  String get leaveInsufficientBalance =>
      'Your balance does not cover this request.';

  @override
  String get leaveNoPolicy => 'No leave policy applies to this type for you.';

  @override
  String get leaveOnProbation => 'This type is not available during probation.';

  @override
  String get leaveCannotCancel => 'This request can no longer be cancelled.';

  @override
  String get leavePayrollLocked =>
      'The payroll period is locked, so this request cannot be changed.';

  @override
  String get openShiftsTitle => 'Open shifts';

  @override
  String get openShiftsNone => 'No open shifts.';

  @override
  String get openShiftsTile => 'Open shifts';

  @override
  String openShiftsCount(int count) {
    return '$count waiting to be taken';
  }

  @override
  String get claim => 'Put your hand up';

  @override
  String get claimTitle => 'Claim this shift';

  @override
  String get claimReason => 'Note for your manager (optional)';

  @override
  String get claimSent => 'Sent to your manager.';

  @override
  String get claimFailed => 'Could not send the request.';

  @override
  String get claimPending => 'Awaiting a decision';

  @override
  String get claimInsufficientRest =>
      'This shift does not leave enough rest between it and your others.';

  @override
  String get claimAlreadyBooked => 'You already have a shift that day.';

  @override
  String get claimNoLongerOpen => 'This shift is no longer open.';

  @override
  String get myAttendanceTitle => 'My attendance';

  @override
  String get myAttendanceTile => 'My attendance';

  @override
  String get myAttendanceSubtitle =>
      'The last seven days, and asking for a fix';

  @override
  String get myAttendanceEmpty => 'Nothing recorded in the last week.';

  @override
  String get correctionAsk => 'Ask for a correction';

  @override
  String get correctionTitle => 'Correction request';

  @override
  String get correctionKind => 'What needs correcting';

  @override
  String get correctionMissingPunch => 'A punch is missing';

  @override
  String get correctionTimeWrong => 'A recorded time is wrong';

  @override
  String get correctionWholeDay => 'The whole day is missing';

  @override
  String get correctionCheckIn => 'Check-in time';

  @override
  String get correctionCheckOut => 'Check-out time';

  @override
  String get correctionUnset => 'Unchanged';

  @override
  String get correctionReason => 'What happened?';

  @override
  String get correctionSend => 'Send request';

  @override
  String get correctionSent => 'Sent to your manager.';

  @override
  String get correctionFailed => 'Could not send the request.';

  @override
  String get correctionNeedsTime => 'Set a check-in or a check-out time.';

  @override
  String get correctionPending => 'Correction pending';

  @override
  String get overtimeTitle => 'Overtime';

  @override
  String get overtimeTile => 'Overtime';

  @override
  String get overtimeSubtitle => 'Claim hours for a day you worked';

  @override
  String get overtimeNone => 'No requests yet.';

  @override
  String get overtimeNew => 'Request overtime';

  @override
  String get overtimeKind => 'Kind of overtime';

  @override
  String get overtimeDate => 'Day';

  @override
  String get overtimePickDate => 'Pick the day';

  @override
  String get overtimeHours => 'Hours';

  @override
  String get overtimeReason => 'Reason (optional)';

  @override
  String get overtimeSend => 'Send request';

  @override
  String get overtimeSent => 'Sent to your manager.';

  @override
  String get overtimeFailed => 'Could not send the request.';

  @override
  String get overtimeDuplicate =>
      'You already have an overtime request for that day.';

  @override
  String get overtimeKindPlanned => 'Planned';

  @override
  String get overtimeKindUnplanned => 'Unplanned';

  @override
  String get overtimeKindEmergency => 'Emergency';

  @override
  String get overtimeKindRoster => 'From the roster';

  @override
  String get overtimeKindHoliday => 'On a holiday';

  @override
  String get overtimeKindNight => 'Night';

  @override
  String get overtimeStatusPending => 'Awaiting a decision';

  @override
  String get overtimeStatusApproved => 'Approved';

  @override
  String get overtimeStatusRejected => 'Rejected';

  @override
  String get overtimeStatusValidated => 'Confirmed';

  @override
  String overtimeHoursCount(num hours, String hoursText) {
    String _temp0 = intl.Intl.pluralLogic(
      hours,
      locale: localeName,
      other: '$hoursText hours',
      one: '1 hour',
    );
    return '$_temp0';
  }

  @override
  String overtimeValidated(String hours) {
    return 'Counted: $hours';
  }

  @override
  String get sectionMine => 'My requests and record';

  @override
  String get sectionTeam => 'My team';

  @override
  String get openPool => 'Staffing pool eligibility';

  @override
  String get breakTitle => 'Service break';

  @override
  String get breakNoTeam => 'You manage nobody.';

  @override
  String get breakEmployee => 'Employee';

  @override
  String get breakExisting => 'Recorded breaks';

  @override
  String get breakNone => 'No breaks on record for this employee.';

  @override
  String get breakRecordHeading => 'Record a new break';

  @override
  String get breakFrom => 'From';

  @override
  String get breakTo => 'To';

  @override
  String get breakReason => 'Reason';

  @override
  String get breakPresetRehire => 'Rehire';

  @override
  String get breakPresetUnpaidLeave => 'Unpaid leave';

  @override
  String get breakPresetSecondment => 'Secondment';

  @override
  String get breakSeniority => 'Seniority';

  @override
  String get breakLeave => 'Leave accrual';

  @override
  String get breakBenefits => 'Benefits';

  @override
  String get breakEndOfService => 'End-of-service gratuity';

  @override
  String get breakEffectLive =>
      'Actually applied to the gratuity calculation today.';

  @override
  String get breakEffectRecorded =>
      'Recorded only — no calculation reads it yet.';

  @override
  String breakCuts(String days, String list) {
    return '$days days excluded from: $list';
  }

  @override
  String get breakCutsBody =>
      'The other calculations are unchanged — check this is what the policy says.';

  @override
  String get breakCutsNothing => 'Excludes nothing';

  @override
  String get breakCutsNothingBody =>
      'The break is recorded for history only and takes no day out of any calculation.';

  @override
  String get breakRecord => 'Record break';

  @override
  String get breakConfirmTitle => 'Confirm';

  @override
  String breakConfirmBody(String name, int days) {
    return 'A $days-day break will be recorded for $name. It cannot be deleted afterwards, only closed.';
  }

  @override
  String get breakRecorded => 'Break recorded.';

  @override
  String get breakFailed => 'Could not record the break.';

  @override
  String get openBreaks => 'Service break';

  @override
  String get navHome => 'Home';

  @override
  String get navPreferences => 'Preferences';

  @override
  String get navApprovals => 'Approvals';

  @override
  String get navTeam => 'Team';

  @override
  String get navPool => 'Coverage';

  @override
  String get attendanceTitle => 'Team attendance';

  @override
  String attendanceWindow(int days) {
    return 'Last $days days';
  }

  @override
  String get attendanceExceptionsOnly =>
      'Exceptions only (the system\'s own definition)';

  @override
  String get attendanceNone => 'No attendance records in this period.';

  @override
  String get attendanceNoExceptions => 'No exceptions in this period.';

  @override
  String get attendanceNoPunches => 'No punches';

  @override
  String attendanceWorked(String hours) {
    return 'Worked ${hours}h';
  }

  @override
  String attendanceRequired(String hours) {
    return 'Required ${hours}h';
  }

  @override
  String attendanceLate(int minutes) {
    return '$minutes min late';
  }

  @override
  String attendanceEarly(int minutes) {
    return 'Left $minutes min early';
  }

  @override
  String attendanceOvertime(String hours) {
    return '${hours}h overtime';
  }

  @override
  String get attendanceMissingPunch => 'Missing punch';

  @override
  String get attendanceAbsent => 'Absent';

  @override
  String get attendanceOnLeave => 'Approved leave';

  @override
  String get navAttendance => 'Attendance';

  @override
  String get employeeTitle => 'Employee file';

  @override
  String get employeeNoTeam => 'You manage nobody.';

  @override
  String employeeStarts(String date) {
    return 'Starts $date';
  }

  @override
  String get employeeActive => 'Active';

  @override
  String get employeeInactive => 'Not active';

  @override
  String get employeeActivationBlocked => 'Activation blocked';

  @override
  String get employeeActivationBlockedScope =>
      'This stops activation by hand and the scheduled job that activates pre-employment staff on their start date.';

  @override
  String get employeeOnboarding => 'Onboarding';

  @override
  String get employeeSkippedCounts =>
      'A skipped task satisfies the activation gate, and nothing records who decided to skip it.';

  @override
  String get taskDone => 'Done';

  @override
  String get taskSkipped => 'Skipped';

  @override
  String get taskMandatoryPending => 'Mandatory · open';

  @override
  String get taskPending => 'Open';

  @override
  String get employeeCredentials => 'Credentials';

  @override
  String get employeeNoCredentials => 'No credentials on record.';

  @override
  String get employeeNoExpiry => 'No expiry';

  @override
  String get employeeExpired => 'Expired';

  @override
  String employeeExpiresInDays(int days) {
    return 'in $days days';
  }

  @override
  String get employeeServiceBreaks => 'Service breaks';

  @override
  String employeeBreakCount(int count) {
    return '$count on record';
  }

  @override
  String get navEmployee => 'Files';

  @override
  String get openEmployee => 'Employee file';

  @override
  String get preferredShiftTitle => 'Preferred shift';

  @override
  String get preferredDepartmentTitle => 'Preferred department';

  @override
  String get noPreference => 'No preference';
}
