// Builds one employee who actually has something to look at, through the real API.
//
// Nothing in this repository creates an Employee: IdentitySeeder makes an app user and stops
// there, so every Employee Self-Service endpoint answers `Ess.NoLinkedEmployee` on a fresh
// database and no ESS screen -- web or mobile -- can be looked at, let alone verified.
//
// The chain below is the shortest one that ends in a linked employee with a shift, a balance and
// an expiring credential. It goes through HTTP rather than the DbContext on purpose: the
// validation, permissions and workflow rules a real caller meets are the ones exercised here, so a
// step that passes means the API genuinely supports it.
//
//   node backend/tools/seed-ess-demo.mjs
//   API_BASE=http://localhost:5080 ADMIN_USER=admin ADMIN_PASS=admin123 node backend/tools/seed-ess-demo.mjs
//
// Idempotent: every step looks for its own record by code first, so re-running adds nothing.

const API_BASE = process.env.API_BASE ?? 'http://localhost:5080';
const ADMIN_USER = process.env.ADMIN_USER ?? 'admin';
const ADMIN_PASS = process.env.ADMIN_PASS ?? 'admin123';
const ROOT = `${API_BASE}/api/v1`;

/// Shared by every seeded login. Demo data on a local database -- the point is that it can be
/// typed from a sheet of paper into a phone, and it is never the password of a real account.
const SEEDED_PASSWORD = process.env.SEEDED_PASSWORD ?? 'Employee@2026';

let token = null;

const iso = (date) => date.toISOString().slice(0, 10);
const daysFromNow = (n) => {
  const date = new Date();
  date.setDate(date.getDate() + n);
  return iso(date);
};

async function call(method, path, body) {
  const response = await fetch(`${ROOT}/${path}`, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    ...(body === undefined ? {} : { body: JSON.stringify(body) }),
  });

  const text = await response.text();
  let payload = null;
  if (text) {
    try {
      payload = JSON.parse(text);
    } catch {
      payload = text;
    }
  }
  return { ok: response.ok, status: response.status, payload };
}

/// List endpoints are paged ({items,totalCount,...}) or bare arrays depending on the area.
const rows = (payload) => (Array.isArray(payload) ? payload : (payload?.items ?? []));

const why = (result) =>
  result.payload?.detail ?? result.payload?.title ?? String(result.payload ?? '').slice(0, 160);

function fail(step, result) {
  throw new Error(`${step} failed (HTTP ${result.status}): ${why(result)}`);
}

/// Find by predicate, create when absent, then read back rather than trusting the create
/// response's shape -- areas return the new id differently, the list never does.
async function ensure(label, listPath, match, createPath, payload) {
  const before = await call('GET', listPath);
  if (!before.ok) fail(`list ${label}`, before);

  const existing = rows(before.payload).find(match);
  if (existing) {
    console.log(`  = ${label} already there (${existing.id})`);
    return existing.id;
  }

  const created = await call('POST', createPath, payload);
  if (!created.ok) fail(`create ${label}`, created);

  const after = await call('GET', listPath);
  if (!after.ok) fail(`re-list ${label}`, after);

  const row = rows(after.payload).find(match);
  if (!row) throw new Error(`create ${label} reported success but the record is not in the list`);

  console.log(`  + ${label} created (${row.id})`);
  return row.id;
}

/// A step that is allowed to be refused without ending the run: the records before it are still
/// worth having, and the reason is more useful printed than thrown. A 409 is how this API says
/// "already done", which on a re-run is the outcome we wanted, not a failure.
async function attempt(label, method, path, body) {
  const result = await call(method, path, body);
  if (result.ok) console.log(`  + ${label}`);
  else if (result.status === 409) console.log(`  = ${label} already done`);
  else console.log(`  ! ${label}: HTTP ${result.status} (${why(result)})`);
  return result.ok;
}

/// A licence the eligibility and expiry-reminder code will actually look at. Both are picky in the
/// same way: a credential is created as a Draft, and every reader -- CredentialExpiryNotificationJob,
/// the staffing-pool eligibility check -- ignores anything that is not Verified or Expiring. Taking
/// it through primary-source verification is what makes it count.
async function ensureVerifiedCredential(label, employeeId, credentialNumber, expiryDate, notes) {
  const credentialId = await ensure(
    label,
    `hr/credentials?employeeId=${employeeId}`,
    (c) => c.credentialNumber === credentialNumber,
    'hr/credentials',
    {
      employeeId,
      category: 'ProfessionalLicense',
      credentialNumber,
      issuingAuthority: 'Palestinian Nursing Council',
      issuingCountry: 'PS',
      issueDate: daysFromNow(-1090),
      expiryDate,
      notes,
      restrictions: null,
    },
  );

  // GET by id answers {credential, verificationHistory}, not the credential on its own.
  const credential = await call('GET', `hr/credentials/${credentialId}`);
  if (credential.payload?.credential?.status !== 'Draft') {
    console.log(`  = ${label} is ${credential.payload?.credential?.status}`);
    return credentialId;
  }

  const submitted = await call('POST', `hr/credentials/${credentialId}/submit`);
  if (!submitted.ok) fail('submit credential', submitted);

  const verificationId = submitted.payload;
  await attempt('verification started', 'PUT', `hr/credentials/verifications/${verificationId}/start`, {
    method: 'PrimarySource',
    source: 'Palestinian Nursing Council',
  });
  await attempt('verification completed', 'PUT', `hr/credentials/verifications/${verificationId}/complete`, {
    verificationResult: 'Verified',
    evidenceNotes: 'Seeded verification.',
    isPrimarySourceVerified: true,
  });

  return credentialId;
}

/// An app user who can sign in as this employee.
///
/// One call, because Access Management owns both halves of this (spec 96): `provision` creates the
/// Identity account and links it to the employee inside one transaction, taking the name and email
/// off the employee record so the account cannot disagree with the file it belongs to. Creating the
/// user through `app-users` and linking it afterwards reaches the same place in two calls that can
/// half-fail.
///
/// The role comes with it: the baseline "Employee" role, which is where `hr:ess:access` comes from.
/// "Manager" is deliberately NOT part of the grant, so an account provisioned this way sees its own
/// record and nothing of anyone else's -- having people report to you does not make you a manager
/// here, an administrator assigning you the role does.
async function ensureProvisionedLogin(employeeId, username, password) {
  const status = await call('GET', `hr/access-management/employees/${employeeId}/status`);
  if (status.ok && status.payload?.userId) {
    console.log(`  = ${status.payload.username} already signs in as employee ${employeeId}`);
    return status.payload.userId;
  }

  const provisioned = await call('POST', `hr/access-management/employees/${employeeId}/provision`, {
    username,
    password,
  });

  if (!provisioned.ok) fail(`provision ${username}`, provisioned);
  console.log(`  + ${username} now resolves to employee ${employeeId}`);
  return provisioned.payload?.id ?? provisioned.payload;
}

async function main() {
  console.log(`\nSeeding ESS demo data against ${API_BASE}\n`);

  console.log('[1] Sign in');
  const login = await call('POST', 'auth/login', { username: ADMIN_USER, password: ADMIN_PASS });
  if (!login.ok) fail('login', login);
  token = login.payload.accessToken;
  const appUserId = login.payload.userId;
  console.log(`  + signed in as ${login.payload.username} (${appUserId})`);

  console.log('[2] Organization, facility, cost centre, org unit');
  const organizationId = await ensure(
    'organization GL',
    'hr/organizations',
    (o) => o.code === 'GL',
    'hr/organizations',
    {
      code: 'GL',
      name: 'GreenLand Health',
      arabicName: 'غرين لاند الصحية',
      legalName: 'GreenLand Health',
      country: 'PS',
    },
  );

  const facilityId = await ensure(
    'facility GLH-01',
    'hr/facilities',
    (f) => f.code === 'GLH-01',
    'hr/facilities',
    {
      organizationId,
      code: 'GLH-01',
      name: 'GreenLand Hospital',
      type: 'Hospital',
      arabicName: 'مستشفى غرين لاند',
      country: 'PS',
    },
  );

  // hr/cost-centers, not billing/cost-centers: both areas own a CreateCostCenterCommand and only
  // HR's is scoped to a facility.
  const costCenterId = await ensure(
    'cost centre CC-NUR',
    `hr/cost-centers?facilityId=${facilityId}`,
    (c) => c.code === 'CC-NUR',
    'hr/cost-centers',
    { facilityId, code: 'CC-NUR', name: 'Nursing', arabicName: 'التمريض' },
  );

  const orgUnitId = await ensure(
    'org unit ICU-3',
    `hr/org-units?facilityId=${facilityId}`,
    (u) => u.code === 'ICU-3',
    'hr/org-units',
    {
      facilityId,
      code: 'ICU-3',
      name: 'Critical Care - Third Floor',
      type: 'Department',
      parentId: null,
      costCenterId,
    },
  );

  console.log('[3] Job architecture');
  const jobFamilyId = await ensure(
    'job family NUR',
    'hr/job-families',
    (j) => j.code === 'NUR',
    'hr/job-families',
    { code: 'NUR', name: 'Nursing', arabicName: 'التمريض' },
  );

  const jobGradeId = await ensure(
    'job grade N2',
    'hr/job-grades',
    (g) => g.code === 'N2',
    'hr/job-grades',
    { code: 'N2', name: 'Nursing Grade 2', level: 2, arabicName: 'درجة تمريض 2' },
  );

  const jobId = await ensure(
    'job NURSE-GEN',
    'hr/jobs',
    (j) => j.code === 'NURSE-GEN',
    'hr/jobs',
    {
      code: 'NURSE-GEN',
      name: 'General Nurse',
      jobFamilyId,
      jobGradeId,
      arabicName: 'ممرض عام',
      jobFunction: 'Clinical',
      jobCategory: 'Nursing',
      jobLevel: 'Staff',
      careerLevel: 'Professional',
      description: 'Bedside nursing care.',
      responsibilities: 'Patient care, medication administration.',
      requiredQualifications: 'Nursing licence',
      requiredEducation: 'BSc Nursing',
      minimumExperienceYears: 1,
      requiredSkills: 'Critical care',
      workingConditions: 'Ward',
      physicalRequirements: 'Standing shifts',
      riskClassification: 'Medium',
    },
  );

  console.log('[4] Establishment and position');
  await ensure(
    'establishment for NURSE-GEN',
    `hr/workforce-establishments?facilityId=${facilityId}`,
    (e) => e.jobId === jobId && e.orgUnitId === orgUnitId,
    'hr/workforce-establishments',
    {
      facilityId,
      orgUnitId,
      jobId,
      approvedHeadcount: 20,
      effectiveFrom: daysFromNow(-90),
      budgetedSalaryTotal: null,
      effectiveTo: null,
    },
  );

  const positionId = await ensure(
    'position POS-NUR-001',
    `hr/positions?facilityId=${facilityId}`,
    (p) => p.code === 'POS-NUR-001',
    'hr/positions',
    {
      code: 'POS-NUR-001',
      jobId,
      facilityId,
      orgUnitId,
      employmentType: 'FullTime',
      costCenterId,
      jobGradeId,
      fte: 1,
      budgetedSalary: null,
      reportingPositionId: null,
      functionalManagerPositionId: null,
      isTemporary: false,
      isActingRole: false,
      isBudgeted: true,
      effectiveDate: daysFromNow(-90),
    },
  );

  console.log('[5] The employee, linked to the signed-in account');
  const employeeId = await ensure(
    'employee EMP-04913',
    'hr/employees?pageSize=100',
    (e) => e.employeeNumber === 'EMP-04913',
    'hr/employees',
    {
      employeeNumber: 'EMP-04913',
      firstName: 'Noura',
      lastName: 'K',
      middleName: null,
      gender: 'Female',
      dateOfBirth: '1994-04-12',
      hireDate: daysFromNow(-90),
      employeeType: 'FullTime',
      positionId,
      fte: 1,
      managerId: null,
      arabicFullName: 'نورة ك.',
      preferredName: 'Noura',
      nationality: 'PS',
      nationalId: null,
      passportNumber: null,
      maritalStatus: null,
      phoneNumber: null,
      mobileNumber: null,
      personalEmail: null,
      workEmail: 'noura.k@greenland.local',
      addressLine: null,
      city: null,
      country: 'PS',
    },
  );

  // Access Management's link (spec 96), which is the one that owns this relationship. The
  // employees endpoint reaches the same place now that Employee keeps its two link fields in
  // step, but this is the door the spec puts it behind.
  const link = await call('PUT', `hr/access-management/employees/${employeeId}/link`, { userId: appUserId });
  if (!link.ok) fail('link user account', link);
  console.log(`  + ${ADMIN_USER} now resolves to employee ${employeeId}`);

  // A manager with no direct reports has no team, and every MSS read resolves the team as
  // "employees whose CurrentManagerId is mine" -- so without this second seat the manager-facing
  // half of the module answers [] however correct it is.
  console.log('[5b] One direct report, so there is a team to manage');
  const reportPositionId = await ensure(
    'position POS-NUR-002',
    `hr/positions?facilityId=${facilityId}`,
    (p) => p.code === 'POS-NUR-002',
    'hr/positions',
    {
      code: 'POS-NUR-002',
      jobId,
      facilityId,
      orgUnitId,
      employmentType: 'FullTime',
      costCenterId,
      jobGradeId,
      fte: 1,
      budgetedSalary: null,
      reportingPositionId: positionId,
      functionalManagerPositionId: null,
      isTemporary: false,
      isActingRole: false,
      isBudgeted: true,
      effectiveDate: daysFromNow(-60),
    },
  );

  const reportId = await ensure(
    'employee EMP-04182',
    'hr/employees?pageSize=100',
    (e) => e.employeeNumber === 'EMP-04182',
    'hr/employees',
    {
      employeeNumber: 'EMP-04182',
      firstName: 'Sara',
      lastName: 'H',
      middleName: null,
      gender: 'Female',
      dateOfBirth: '1996-02-20',
      hireDate: daysFromNow(-60),
      employeeType: 'FullTime',
      positionId: reportPositionId,
      fte: 1,
      managerId: employeeId,
      arabicFullName: 'سارة ح.',
      preferredName: 'Sara',
      nationality: 'PS',
      nationalId: null,
      passportNumber: null,
      maritalStatus: null,
      phoneNumber: null,
      mobileNumber: null,
      personalEmail: null,
      workEmail: 'sara.h@greenland.local',
      addressLine: null,
      city: null,
      country: 'PS',
    },
  );

  // A swap is between two colleagues and is decided by a third person, because neither party may
  // rule on their own request -- ApproveShiftSwapRequest refuses it. With one report the only swap
  // that can exist is with the manager herself, which she is then barred from deciding, so the
  // approvals queue can never be exercised. This second seat is what makes that decision possible.
  console.log('[5c] A second report, so a swap has two parties who are not the manager');
  const secondPositionId = await ensure(
    'position POS-NUR-003',
    `hr/positions?facilityId=${facilityId}`,
    (p) => p.code === 'POS-NUR-003',
    'hr/positions',
    {
      code: 'POS-NUR-003', jobId, facilityId, orgUnitId, employmentType: 'FullTime',
      costCenterId, jobGradeId, fte: 1, budgetedSalary: null, reportingPositionId: positionId,
      functionalManagerPositionId: null, isTemporary: false, isActingRole: false, isBudgeted: true,
      effectiveDate: daysFromNow(-60),
    },
  );

  const colleagueId = await ensure(
    'employee EMP-04517',
    'hr/employees?pageSize=100',
    (e) => e.employeeNumber === 'EMP-04517',
    'hr/employees',
    {
      employeeNumber: 'EMP-04517',
      firstName: 'Layla',
      lastName: 'M',
      middleName: null,
      gender: 'Female',
      dateOfBirth: '1993-07-11',
      hireDate: daysFromNow(-400),
      employeeType: 'FullTime',
      positionId: secondPositionId,
      fte: 1,
      managerId: employeeId,
      arabicFullName: 'ليلى م.',
      preferredName: 'Layla',
      nationality: 'PS',
      nationalId: null,
      passportNumber: null,
      maritalStatus: null,
      phoneNumber: null,
      mobileNumber: null,
      personalEmail: null,
      workEmail: 'layla.m@greenland.local',
      addressLine: null,
      city: null,
      country: 'PS',
    },
  );

  // Until now the only account that could open the app was the administrator's, which happens to
  // be linked to the manager -- so the only thing anyone could ever look at was the manager's view.
  // Both reports are ordinary staff with no one under them, and these two logins are what makes
  // the employee-side half of every screen something that can be seen rather than reasoned about.
  console.log('[5d] A login for each report, so the employee side can be signed into');
  await ensureProvisionedLogin(reportId, 'sara.h', SEEDED_PASSWORD);
  await ensureProvisionedLogin(colleagueId, 'layla.m', SEEDED_PASSWORD);

  console.log('[6] A shift, a published roster, tomorrow on it');
  const shiftId = await ensure(
    'shift D12',
    `hr/shifts?facilityId=${facilityId}`,
    (s) => s.code === 'D12',
    'hr/shifts',
    {
      facilityId,
      code: 'D12',
      name: 'Day 12h',
      type: 'TwelveHour',
      startTime: '07:00:00',
      endTime: '19:00:00',
      crossesMidnight: false,
      breakMinutes: 45,
      gracePeriodMinutes: 10,
      minimumHours: 11,
      maximumHours: 12,
      nightWindowStart: null,
      nightWindowEnd: null,
    },
  );

  // Matched on "covers today" rather than "starts today": a period seeded yesterday still runs,
  // and looking for one that starts on this exact date would add a fresh overlapping roster every
  // day the script is run.
  // A second shift so "which would you rather work" is a question with more than one answer --
  // the preference picker hides itself when a facility offers only one, and a control that cannot
  // be exercised cannot be verified either.
  const nightShiftId = await ensure(
    'shift N12',
    `hr/shifts?facilityId=${facilityId}`,
    (s) => s.code === 'N12',
    'hr/shifts',
    {
      facilityId, code: 'N12', name: 'Night 12h', type: 'TwelveHour',
      startTime: '19:00:00', endTime: '07:00:00', crossesMidnight: true,
      breakMinutes: 45, gracePeriodMinutes: 10, minimumHours: 11, maximumHours: 12,
      nightWindowStart: '22:00:00', nightWindowEnd: '06:00:00',
    },
  );

  const periodStart = daysFromNow(0);
  const rosterId = await ensure(
    'roster period',
    `hr/roster-periods?orgUnitId=${orgUnitId}`,
    (r) =>
      String(r.periodStart).slice(0, 10) <= periodStart &&
      String(r.periodEnd).slice(0, 10) >= periodStart,
    'hr/roster-periods',
    { orgUnitId, periodStart, periodEnd: daysFromNow(13) },
  );

  // Entries can only be added while the period is a draft, and adding the same shift twice is not
  // refused -- so both the entry and the workflow below are gated on the period's own state rather
  // than on a 409 that never comes.
  const tomorrow = daysFromNow(1);
  const existingEntries = await call('GET', `hr/roster-periods/${rosterId}/entries`);
  const alreadyRostered = rows(existingEntries.payload).some(
    (e) => e.employeeId === employeeId && String(e.entryDate).slice(0, 10) === tomorrow,
  );

  if (alreadyRostered) {
    console.log('  = tomorrow already rostered');
  } else {
    await attempt('tomorrow rostered', 'POST', `hr/roster-periods/${rosterId}/entries`, {
      employeeId,
      shiftId,
      entryDate: tomorrow,
      notes: 'Seeded so the home screen has a next shift.',
    });
  }

  // Draft -> review -> approval -> published, because ESS only reads a published roster. Only a
  // draft can enter that chain, so anything else is reported rather than pushed at.
  const period = await call('GET', `hr/roster-periods/${rosterId}`);
  const status = period.payload?.status;
  if (status === 'Draft') {
    for (const step of ['submit-for-review', 'submit-for-approval', 'publish']) {
      if (!(await attempt(`roster ${step}`, 'PUT', `hr/roster-periods/${rosterId}/${step}`))) break;
    }
  } else {
    console.log(`  = roster is ${status}`);
  }

  console.log('[7] Leave type and opening balance');
  const leaveTypeId = await ensure(
    'leave type ANNUAL',
    'hr/leave-types',
    (t) => t.code === 'ANNUAL',
    'hr/leave-types',
    {
      code: 'ANNUAL',
      name: 'Annual Leave',
      isPaid: true,
      arabicName: 'إجازة سنوية',
      isUsedForLateArrivalDeduction: false,
    },
  );

  await attempt('21 days opening balance', 'POST', 'hr/leave-balances/opening-balance', {
    employeeId,
    leaveTypeId,
    policyYear: new Date().getFullYear(),
    openingBalance: 21,
    effectiveDate: daysFromNow(-90),
    notes: 'Seeded opening balance.',
  });

  // The manager's approval screen is a list of other people's pending requests, so it needs one
  // that is not the manager's own. Created through the admin endpoint because the self-service
  // one files against whoever is signed in, and this script is signed in as the administrator.
  console.log('[7b] A pending request for the manager to decide');
  await attempt('opening balance for the report', 'POST', 'hr/leave-balances/opening-balance', {
    employeeId: reportId,
    leaveTypeId,
    policyYear: new Date().getFullYear(),
    openingBalance: 19,
    effectiveDate: daysFromNow(-60),
    notes: 'Seeded opening balance.',
  });

  // A leave request is refused outright without a policy for the employee's type and leave type,
  // so the policy comes first -- LeaveRequest.NoPolicy, not a validation quibble.
  await ensure(
    'annual leave policy',
    `hr/leave-policies?leaveTypeId=${leaveTypeId}`,
    (p) => p.leaveTypeId === leaveTypeId,
    'hr/leave-policies',
    {
      leaveTypeId,
      effectiveFrom: daysFromNow(-365),
      facilityId: null,
      employeeType: null,
      gender: null,
      minJobGradeLevel: null,
      annualEntitlementDays: 21,
      accrualFrequency: 'Monthly',
      accrualAmountPerPeriod: 1.75,
      requiresProbationComplete: false,
      minServiceMonths: null,
      minRequestDays: null,
      maxRequestDays: null,
      carryForwardAllowed: false,
      carryForwardMaxDays: null,
      expiryMonthsAfterYearEnd: null,
      requiresAttachmentAboveDays: null,
      requiresHrApproval: false,
      allowEncashment: false,
      maxEncashmentDaysPerYear: null,
      allowNegativeBalance: false,
      maxNegativeBalanceDays: null,
    },
  );

  // Looks for a PENDING one specifically: once the approvals screen has been used the old request
  // is approved, and a seeder that counts it as "already there" leaves nothing to decide the next
  // time anyone wants to try that screen.
  const existingRequests = await call('GET', `hr/leave-requests?employeeId=${reportId}`);
  if (rows(existingRequests.payload).some((r) => r.status === 'Pending')) {
    console.log('  = a pending leave request is already waiting');
  } else {
    await attempt('annual leave requested', 'POST', 'hr/leave-requests', {
      employeeId: reportId,
      leaveTypeId,
      startDate: daysFromNow(15),
      endDate: daysFromNow(21),
      isHalfDay: false,
      reason: 'Seeded so the approvals screen has something to decide.',
      attachmentDocumentId: null,
    });
  }

  console.log('[8] A credential that expires in 12 days, verified');
  await ensureVerifiedCredential(
    'nursing licence', employeeId, 'RN-2026-04913', daysFromNow(12),
    'Seeded to sit inside the expiry-reminder window.',
  );

  // Spec 163's eligibility check compares a member's real competencies and credentials against
  // what the target department's positions require. With one department and no requirements every
  // member passes everywhere, which proves nothing -- so there is a second department that demands
  // a competency only one of the two holds.
  console.log('[8b] A staffing pool with two departments that do not want the same thing');
  const erUnitId = await ensure(
    'org unit ER-1',
    `hr/org-units?facilityId=${facilityId}`,
    (u) => u.code === 'ER-1',
    'hr/org-units',
    { facilityId, code: 'ER-1', name: 'Emergency', type: 'Department', parentId: null, costCenterId },
  );

  const erPositionId = await ensure(
    'position POS-NUR-ER-001',
    `hr/positions?facilityId=${facilityId}`,
    (p) => p.code === 'POS-NUR-ER-001',
    'hr/positions',
    {
      code: 'POS-NUR-ER-001', jobId, facilityId, orgUnitId: erUnitId, employmentType: 'FullTime',
      costCenterId, jobGradeId, fte: 1, budgetedSalary: null, reportingPositionId: null,
      functionalManagerPositionId: null, isTemporary: false, isActingRole: false, isBudgeted: true,
      effectiveDate: daysFromNow(-60),
    },
  );

  const competencyId = await ensure(
    'competency CC-TRIAGE',
    'hr/competencies',
    (c) => c.code === 'CC-TRIAGE',
    'hr/competencies',
    { code: 'CC-TRIAGE', name: 'Emergency Triage', description: 'Required to float into Emergency.', type: 'Clinical' },
  );

  const linked = await call('GET', `hr/competencies/positions/${erPositionId}`);
  if (rows(linked.payload).some((c) => c.competencyId === competencyId)) {
    console.log('  = competency already required by the Emergency position');
  } else {
    await attempt('competency required by Emergency', 'POST', 'hr/competencies/positions', {
      positionId: erPositionId, competencyId, isMandatory: true, requiredLevel: 'Intermediate',
    });
  }

  const assessments = await call('GET', `hr/competencies/assessments?employeeId=${employeeId}&competencyId=${competencyId}`);
  if (rows(assessments.payload).length > 0) {
    console.log('  = assessment already recorded');
  } else {
    await attempt('one of the two assessed competent', 'POST', 'hr/competencies/assessments', {
      employeeId, competencyId, assessorId: employeeId, assessmentDate: daysFromNow(-30),
      assessmentMethod: 'Observation', score: null, result: 'Competent', level: 'Expert',
      evidence: 'Seeded so eligibility has something to discriminate on.',
      expiryDate: daysFromNow(300), reassessmentDate: null,
    });
  }

  const poolId = await ensure(
    'staffing pool',
    'hr/staffing-pools',
    (p) => p.name === 'Floating Nursing Pool',
    'hr/staffing-pools',
    { name: 'Floating Nursing Pool', description: 'Nurses who can cover other departments.' },
  );

  const pool = await call('GET', `hr/staffing-pools/${poolId}`);
  const memberIds = rows(pool.payload?.members).map((m) => m.employeeId);
  for (const [label, id] of [['the manager', employeeId], ['the report', reportId]]) {
    if (memberIds.includes(id)) {
      console.log(`  = ${label} already in the pool`);
    } else {
      await attempt(`${label} added to the pool`, 'POST', `hr/staffing-pools/${poolId}/members`, { employeeId: id });
    }
  }

  const eligibleUnitIds = rows(pool.payload?.eligibleDepartments).map((d) => d.orgUnitId);
  for (const [label, id] of [['Critical Care', orgUnitId], ['Emergency', erUnitId]]) {
    if (eligibleUnitIds.includes(id)) {
      console.log(`  = ${label} already an eligible department`);
    } else {
      await attempt(`${label} made an eligible department`, 'POST', `hr/staffing-pools/${poolId}/eligible-departments`, { orgUnitId: id });
    }
  }

  // A nursing licence is only a requirement because a business rule says so -- the eligibility
  // check reads the Business Rule Engine (spec 101) for "what does this job demand", and with no
  // rule configured a lapsing licence costs nobody anything and the warning never fires. This is
  // also what makes the two members differ on the same day: one licence runs out this month, the
  // other has years on it.
  console.log('[8c] The rule that makes a licence worth having, and a colleague who has a current one');
  const ruleId = await ensure(
    'rule: nursing jobs require a licence',
    `hr/business-rules?category=Credentialing.RequiredForJob`,
    (r) => r.key === 'NURSE-GEN-LICENCE',
    'hr/business-rules',
    {
      key: 'NURSE-GEN-LICENCE',
      name: 'General Nurse requires a professional licence',
      category: 'Credentialing.RequiredForJob',
      conditionJson: JSON.stringify({ field: 'Job.Code', operator: 'Equals', value: 'NURSE-GEN' }),
      actionsJson: JSON.stringify([{ actionType: 'RequireCredentialType', value: 'ProfessionalLicense' }]),
      priority: 1,
      effectiveFrom: daysFromNow(-365),
      effectiveTo: null,
    },
  );

  // Rules are created inactive so a half-written one cannot start refusing people mid-edit.
  const rule = await call('GET', `hr/business-rules/${ruleId}`);
  if (rule.payload?.isActive) console.log('  = rule already active');
  else await attempt('rule activated', 'PUT', `hr/business-rules/${ruleId}/activate`);

  await ensureVerifiedCredential(
    'the report\'s licence', reportId, 'RN-2024-04182', daysFromNow(620),
    'Seeded well outside the window, so the two members do not look alike.',
  );

  // The colleague is not in the pool, so this is not about eligibility -- a nurse without a valid
  // licence cannot be handed a shift at all, and the swap further down would be refused before it
  // was ever raised.
  await ensureVerifiedCredential(
    'the colleague\'s licence', colleagueId, 'RN-2023-04517', daysFromNow(500),
    'Seeded so a shift can be handed to her at all.',
  );

  // Attendance is not something an endpoint creates directly: punches come in, then a
  // recalculation turns them into the day's record. Seeded late on purpose -- a clean day proves
  // the screen renders, a late one proves it can tell you something. Twenty minutes rather than
  // the four the designs draw, because the seeded shift grants ten minutes' grace and an arrival
  // inside that is genuinely not late.
  //
  // The day has to be one the employee is rostered on, or there is no shift to be late against:
  // with no roster entry the recalculation reads requiredMinutes as zero, records no lateness at
  // all, and books the entire shift as overtime.
  console.log('[8d] A worked day, clocked in twenty minutes late');
  const attendanceDay = daysFromNow(0);

  // The recalculation measures the day against the employee's standing EmployeeShiftAssignment,
  // not against the roster entry -- so without an assignment there are no required minutes and
  // nothing to be late for, however carefully the roster is built.
  const assignments = await call('GET', `hr/employee-shift-assignments?employeeId=${reportId}`);
  if (rows(assignments.payload).length > 0) {
    console.log('  = the report already has a standing shift');
  } else {
    await attempt('standing shift assigned', 'POST', 'hr/employee-shift-assignments', {
      employeeId: reportId,
      shiftId,
      effectiveFrom: daysFromNow(-60),
    });
  }

  const dayEntries = await call('GET', `hr/roster-periods/${rosterId}/entries`);
  if (dayEntries.ok && rows(dayEntries.payload).some(
        (e) => e.employeeId === reportId && String(e.entryDate).slice(0, 10) === attendanceDay)) {
    console.log('  = the report is already rostered for that day');
  } else {
    await attempt('the report rostered for that day', 'POST', `hr/roster-periods/${rosterId}/entries`, {
      employeeId: reportId,
      shiftId,
      entryDate: attendanceDay,
      notes: 'Seeded so the attendance day has a shift to measure against.',
    });
  }
  const punches = [
    { type: 'CheckIn', at: `${attendanceDay}T07:20:00+00:00` },
    { type: 'CheckOut', at: `${attendanceDay}T19:00:00+00:00` },
  ];

  const existingAttendance = await call(
    'GET',
    `hr/mss/team/attendance?dateFrom=${attendanceDay}&dateTo=${attendanceDay}`,
  );

  if (rows(existingAttendance.payload).some((r) => r.employeeId === reportId)) {
    console.log('  = the day is already on record');
  } else {
    for (const punch of punches) {
      await attempt(`${punch.type} punch`, 'POST', 'hr/raw-attendance/manual', {
        employeeId: reportId,
        punchTimestamp: punch.at,
        punchType: punch.type,
        source: 'Manual',
        location: 'Seeded',
      });
    }
    await attempt('attendance recalculated', 'POST', 'hr/attendance/recalculate', {
      employeeId: reportId,
      dateFrom: attendanceDay,
      dateTo: attendanceDay,
    });
  }

  // Spec 43's onboarding, and the gate it holds: an in-progress instance with an incomplete
  // mandatory task blocks activation, both by hand and for the scheduled job that activates
  // pre-employment staff on their start date. Seeded with one mandatory task still open so the
  // gate is actually closed -- an instance where everything is done proves nothing about it.
  console.log('[8e] An onboarding case with the activation gate closed');
  const templateId = await ensure(
    'onboarding template',
    'hr/onboarding-templates',
    (t) => t.name === 'Nursing Onboarding',
    'hr/onboarding-templates',
    {
      name: 'Nursing Onboarding',
      description: 'What a new nurse has to finish before they can be activated.',
      jobId: null,
      employeeType: null,
      orgUnitId: null,
      facilityId,
      tasks: [
        { taskName: 'Occupational safety declaration', description: null, ownerRole: 'HR', dueDaysFromStart: 3, isMandatory: true, requiredEvidence: 'Signed form', sequence: 1 },
        { taskName: 'Professional credential verified', description: null, ownerRole: 'HR', dueDaysFromStart: 5, isMandatory: true, requiredEvidence: null, sequence: 2 },
        { taskName: 'Infection control training', description: null, ownerRole: 'Manager', dueDaysFromStart: 7, isMandatory: false, requiredEvidence: null, sequence: 3 },
      ],
    },
  );

  const cases = await call('GET', `hr/onboarding?employeeId=${reportId}`);
  if (rows(cases.payload).length > 0) {
    console.log('  = an onboarding case already exists');
  } else {
    await attempt('onboarding started', 'POST', 'hr/onboarding/start', {
      employeeId: reportId,
      templateId,
    });

    // One of the two mandatory tasks done, the other left open: 1 of 3 complete, and the gate shut
    // on the one that is not.
    const started = await call('GET', `hr/onboarding?employeeId=${reportId}`);
    const caseId = rows(started.payload)[0]?.id;
    if (caseId) {
      const detail = await call('GET', `hr/onboarding/${caseId}`);
      const tasks = detail.payload?.tasks ?? [];
      const verified = tasks.find((t) => t.taskName === 'Professional credential verified');
      if (verified) {
        await attempt('one mandatory task completed', 'PUT', `hr/onboarding/tasks/${verified.id}/complete`, {
          evidenceNote: 'Seeded as done so the case is genuinely part-finished.',
        });
      }
    }
  }

  // The fourth approval queue. A swap is the only one whose subject is two people, so it needs two
  // rostered shifts that are worth exchanging -- the report's own day shift proves nothing against
  // another day shift. It is raised through the admin endpoint rather than self-service because
  // self-service acts as whoever is signed in, and the request has to come from the report for it
  // to reach the manager's queue at all.
  console.log('[8f] A shift swap waiting on the manager');
  const swapDate = daysFromNow(2);
  const allEntries = await call('GET', `hr/roster-periods/${rosterId}/entries`);
  const hasEntry = (id, date) =>
    rows(allEntries.payload).some((e) => e.employeeId === id && String(e.entryDate).slice(0, 10) === date);

  // Two clear days apart. A night shift handed to someone working the very next morning is
  // refused outright -- ShiftSwapRequest.InsufficientRest, the 11-hour minimum -- so a seeded pair
  // that close proves only that the rule works, and leaves the approvals queue empty.
  for (const [who, id, shift, date] of [
    ['the report', reportId, nightShiftId, swapDate],
    ['the colleague', colleagueId, shiftId, daysFromNow(4)],
  ]) {
    if (hasEntry(id, date)) continue;
    await attempt(`${who} rostered for the swap`, 'POST', `hr/roster-periods/${rosterId}/entries`, {
      employeeId: id, shiftId: shift, entryDate: date,
      notes: 'Seeded so a swap has two different shifts to weigh.',
    });
  }

  const refreshed = await call('GET', `hr/roster-periods/${rosterId}/entries`);
  const entryFor = (id, date) =>
    rows(refreshed.payload).find((e) => e.employeeId === id && String(e.entryDate).slice(0, 10) === date);
  const reportNight = entryFor(reportId, swapDate);
  const colleagueDay = entryFor(colleagueId, daysFromNow(4));

  const openSwaps = await call('GET', `hr/shift-marketplace?employeeId=${reportId}&status=Pending`);
  if (rows(openSwaps.payload).length > 0) {
    console.log('  = a pending swap is already waiting');
  } else if (!reportNight || !colleagueDay) {
    console.log('  ! neither entry is there to swap');
  } else {
    await attempt('night shift offered in exchange for a day', 'POST', 'hr/shift-marketplace', {
      type: 'Swap',
      requesterEmployeeId: reportId,
      requesterEntryId: reportNight.id,
      targetEmployeeId: colleagueId,
      targetEntryId: colleagueDay.id,
      reason: 'Seeded so the approvals screen has a swap to decide.',
    });
  }


  // A roster entry with nobody on it. RosterEntry.EmployeeId is nullable for exactly this, and
  // hr/ess/roster/periods/{id}/open-shifts is the half of the marketplace an employee can act on
  // alone -- claiming one raises a Pickup request that lands in the manager's swap queue.
  console.log('[8g] A shift on the roster with nobody on it');
  const openDate = daysFromNow(5);
  const withOpen = await call('GET', `hr/roster-periods/${rosterId}/entries`);
  if (rows(withOpen.payload).some((e) => !e.employeeId && String(e.entryDate).slice(0, 10) === openDate)) {
    console.log('  = an open shift is already there');
  } else {
    await attempt('night shift left unassigned', 'POST', `hr/roster-periods/${rosterId}/entries`, {
      employeeId: null,
      shiftId: nightShiftId,
      entryDate: openDate,
      notes: 'Seeded so there is something on the noticeboard to volunteer for.',
    });
  }

  // A day the recalculation could not close: a check-in and no check-out. This is what an
  // attendance correction is for, and without one the employee's own attendance screen has
  // nothing on it worth asking about.
  // Two of them, because a correction request is terminal: once a day has been queried the card
  // stops offering the button, and a screen seeded with exactly one has nothing to try twice.
  console.log('[8h] Two days with a punch missing, for the manager herself');
  const missingDays = [daysFromNow(-1), daysFromNow(-2)];
  const ownAssignments = await call('GET', `hr/employee-shift-assignments?employeeId=${employeeId}`);
  if (rows(ownAssignments.payload).length === 0) {
    await attempt('standing shift assigned', 'POST', 'hr/employee-shift-assignments', {
      employeeId, shiftId, effectiveFrom: daysFromNow(-60),
    });
  }

  for (const missingDay of missingDays) {
    const ownDay = await call('GET', `hr/attendance?employeeId=${employeeId}&dateFrom=${missingDay}&dateTo=${missingDay}`);
    if (rows(ownDay.payload).length > 0) {
      console.log(`  = ${missingDay} is already on record`);
      continue;
    }

    await attempt(`CheckIn on ${missingDay}, and no CheckOut`, 'POST', 'hr/raw-attendance/manual', {
      employeeId,
      punchTimestamp: `${missingDay}T07:05:00+00:00`,
      punchType: 'CheckIn',
      source: 'Manual',
      location: 'Seeded',
    });
    await attempt('attendance recalculated', 'POST', 'hr/attendance/recalculate', {
      employeeId, dateFrom: missingDay, dateTo: missingDay,
    });
  }

  // The approvals screen's third queue. Raised through the admin endpoint rather than
  // self-service for the same reason the swap is: self-service acts as whoever is signed in, and
  // this has to come from the report to reach the manager.
  console.log('[8i] Overtime waiting on the manager');
  const overtimeDate = daysFromNow(-1);
  const openOvertime = await call('GET', `hr/overtime?employeeId=${reportId}`);
  if (rows(openOvertime.payload).some((o) => o.status === 'Pending')) {
    console.log('  = an overtime request is already waiting');
  } else {
    await attempt('two hours claimed for yesterday', 'POST', 'hr/overtime', {
      employeeId: reportId,
      requestedByEmployeeId: reportId,
      type: 'Unplanned',
      overtimeDate,
      requestedHours: 2,
      reason: 'Seeded so the approvals screen has overtime to decide.',
    });
  }

  // The second login would otherwise open onto a screen with a shift on it and nothing else: the
  // colleague was seeded to be the other party to a swap, which needs a roster entry and a licence
  // and nothing more. A balance and one closed day are what make her app the ordinary case --
  // staff with a record and no exceptions on it -- next to the report, whose every screen has
  // something pending on it.
  console.log('[8j] A balance and a clean day for the colleague');
  await attempt('opening balance for the colleague', 'POST', 'hr/leave-balances/opening-balance', {
    employeeId: colleagueId,
    leaveTypeId,
    policyYear: new Date().getFullYear(),
    openingBalance: 24,
    effectiveDate: daysFromNow(-400),
    notes: 'Seeded opening balance.',
  });

  const colleagueAssignments = await call('GET', `hr/employee-shift-assignments?employeeId=${colleagueId}`);
  if (rows(colleagueAssignments.payload).length === 0) {
    await attempt('standing shift assigned', 'POST', 'hr/employee-shift-assignments', {
      employeeId: colleagueId, shiftId, effectiveFrom: daysFromNow(-400),
    });
  }

  const colleagueDayWorked = daysFromNow(-1);
  const colleagueRecord = await call(
    'GET', `hr/attendance?employeeId=${colleagueId}&dateFrom=${colleagueDayWorked}&dateTo=${colleagueDayWorked}`);
  if (rows(colleagueRecord.payload).length > 0) {
    console.log(`  = ${colleagueDayWorked} is already on record`);
  } else {
    for (const punch of [
      { type: 'CheckIn', at: `${colleagueDayWorked}T06:55:00+00:00` },
      { type: 'CheckOut', at: `${colleagueDayWorked}T19:05:00+00:00` },
    ]) {
      await attempt(`${punch.type} punch`, 'POST', 'hr/raw-attendance/manual', {
        employeeId: colleagueId,
        punchTimestamp: punch.at,
        punchType: punch.type,
        source: 'Manual',
        location: 'Seeded',
      });
    }
    await attempt('attendance recalculated', 'POST', 'hr/attendance/recalculate', {
      employeeId: colleagueId, dateFrom: colleagueDayWorked, dateTo: colleagueDayWorked,
    });
  }

  console.log('\n[9] What the employee can now see');
  const checks = [
    ['profile', 'hr/ess/profile'],
    ['next shift', 'hr/ess/roster/periods'],
    ['leave balance', 'hr/ess/leave-balances'],
    ['credentials', 'hr/ess/credentials'],
    ['payslips', 'hr/ess/payslips'],
    ['my preferences', 'hr/ess/preferences'],
    ['team roster', 'hr/mss/team/roster/periods'],
    ['team preferences', `hr/employee-preferences/by-org-unit/${orgUnitId}`],
    ['leave approvals', 'hr/mss/approvals/leave'],
    ['attendance approvals', 'hr/mss/approvals/attendance-corrections'],
    ['overtime approvals', 'hr/mss/approvals/overtime'],
    ['staffing pools', 'hr/staffing-pools'],
    ['swap approvals', 'hr/mss/approvals/shift-swap'],
    ['leave types', 'hr/ess/lookups/leave-types'],
    ['my leave requests', 'hr/ess/leave-requests'],
    ['my attendance', `hr/ess/attendance?dateFrom=${daysFromNow(-7)}&dateTo=${daysFromNow(0)}`],
    ['my overtime', 'hr/ess/overtime-requests'],
    ['pool eligibility', `hr/staffing-pools/${poolId}/eligible-for-department/${erUnitId}`],
    ['team attendance', `hr/mss/team/attendance?dateFrom=${daysFromNow(-7)}&dateTo=${daysFromNow(0)}`],
    ['onboarding', `hr/onboarding?employeeId=${reportId}`],
  ];

  let green = 0;
  for (const [label, path] of checks) {
    const result = await call('GET', path);
    const listed = Array.isArray(result.payload) || result.payload?.items !== undefined;
    const detail = result.ok ? (listed ? ` - ${rows(result.payload).length} row(s)` : '') : ` (${why(result)})`;
    console.log(`  ${result.ok ? 'OK  ' : 'FAIL'} ${label.padEnd(14)} HTTP ${result.status}${detail}`);
    if (result.ok) green++;
  }

  console.log(`\n${green}/${checks.length} ESS endpoints answer for a real employee.`);
  console.log('Payslips stay empty on purpose: one needs a whole payroll run (collect -> calculate ->');
  console.log('validate -> approve), which is its own chain and is not seeded here.');

  console.log('\nWho can sign in, and what each one is for:');
  for (const [username, password, who] of [
    [ADMIN_USER, ADMIN_PASS, 'Administrator, linked to Noura K -- everything, plus the manager screens'],
    ['sara.h', SEEDED_PASSWORD, 'Employee, Sara H -- reports to Noura, something pending on every screen'],
    ['layla.m', SEEDED_PASSWORD, 'Employee, Layla M -- reports to Noura, an ordinary record with nothing pending'],
  ]) {
    console.log(`  ${username.padEnd(10)} ${password.padEnd(14)} ${who}`);
  }
  console.log('');
}

main().catch((error) => {
  console.error(`\n${error.message}\n`);
  process.exit(1);
});
