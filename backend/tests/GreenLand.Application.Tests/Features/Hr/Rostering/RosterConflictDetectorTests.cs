using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetJobCredentialRequirements;
using GreenLand.Application.Features.Hr.Rostering;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.Rostering;

/// <summary>
/// <see cref="RosterConflictDetector"/> is the Roster Rule Engine (spec §39-40) that
/// <c>PublishRosterPeriodCommandHandler</c> depends on to block publishing an unsafe roster -- confirmed via
/// grep to have had zero dedicated test coverage before this file. Per the detector's own class doc comment,
/// only 6 of the 9 <see cref="RosterConflictType"/> values are actually ever emitted by this build:
/// <see cref="RosterConflictType.Understaffing"/>, <see cref="RosterConflictType.DoubleBooking"/>,
/// <see cref="RosterConflictType.RestViolation"/>, <see cref="RosterConflictType.MaxConsecutiveShiftViolation"/>,
/// <see cref="RosterConflictType.ExpiredCompetency"/>, and <see cref="RosterConflictType.InvalidCredential"/>.
/// <see cref="RosterConflictType.MissingRequiredSkill"/> is deliberately folded into Understaffing rather than
/// raised as its own conflict, and <see cref="RosterConflictType.Overstaffing"/>/<see cref="RosterConflictType.ExcessiveOvertime"/>
/// are deliberately not modeled at all (no maximum-headcount field and no real roster-period Attendance data to
/// check against) -- so there is no real detector behavior for those three to test without inventing a new
/// feature, which is out of scope here. Every one of the 6 real types below gets one positive (conflict
/// correctly raised) and one negative (no false positive) case; the <see cref="RosterConflictType.RestViolation"/>
/// and <see cref="RosterConflictType.MaxConsecutiveShiftViolation"/> cases are deliberately placed exactly on
/// their documented thresholds (11 hours rest, 6 consecutive days) rather than using an obviously-fine/
/// obviously-bad gap, to prove the boundary itself (a strict `&lt;`/`&gt;` comparison) is handled correctly.
/// </summary>
public sealed class RosterConflictDetectorTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _jobId;

    public RosterConflictDetectorTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _jobId = job.Id;
    }

    private Guid CreateOrgUnit(string code)
    {
        var orgUnit = OrgUnit.Create(_facilityId, code, code, OrgUnitType.Department);
        _fixture.DbContext.OrgUnits.Add(orgUnit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return orgUnit.Id;
    }

    private Guid CreateShift(string code, TimeOnly startTime, TimeOnly endTime, bool crossesMidnight)
    {
        var shift = Shift.Create(
            _facilityId, code, code, ShiftType.EightHour, startTime, endTime, crossesMidnight,
            breakMinutes: 30, gracePeriodMinutes: 10, minimumHours: 1m, maximumHours: 16m,
            nightWindowStart: null, nightWindowEnd: null);

        _fixture.DbContext.Shifts.Add(shift);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return shift.Id;
    }

    private Guid CreateEmployee(string code, Guid orgUnitId)
    {
        var position = Position.Create($"POS-{code}", _jobId, _facilityId, orgUnitId, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            code, PersonName.Create("Test", code), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return employee.Id;
    }

    private Guid CreateRosterPeriod(Guid orgUnitId, DateOnly start, DateOnly end)
    {
        var period = RosterPeriod.Create(orgUnitId, start, end);
        _fixture.DbContext.RosterPeriods.Add(period);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return period.Id;
    }

    private void CreateRosterEntry(Guid periodId, Guid? employeeId, Guid shiftId, DateOnly date)
    {
        var entry = RosterEntry.Create(periodId, employeeId, shiftId, date, null);
        _fixture.DbContext.RosterEntries.Add(entry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void CreateRosterRequirement(Guid orgUnitId, Guid shiftId, int minimumCount)
    {
        var requirement = RosterRequirement.Create(orgUnitId, shiftId, _jobId, null, minimumCount, null);
        _fixture.DbContext.RosterRequirements.Add(requirement);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Guid CreateCredentialWithStatus(Guid employeeId, CredentialVerificationStatus targetStatus)
    {
        var credential = Credential.Create(
            employeeId, CredentialCategory.ProfessionalLicense, $"LIC-{Guid.NewGuid():N}", "Ministry of Health",
            null, new DateOnly(2020, 1, 1), new DateOnly(2030, 1, 1), null, null);

        if (targetStatus != CredentialVerificationStatus.Draft)
        {
            credential.SubmitForVerification();
            credential.MarkVerified("QA Officer", DateTimeOffset.UtcNow, "Manual", "Registry", true);

            switch (targetStatus)
            {
                case CredentialVerificationStatus.Verified:
                    break;
                case CredentialVerificationStatus.Expired:
                    credential.MarkExpired();
                    break;
                case CredentialVerificationStatus.Suspended:
                    credential.Suspend();
                    break;
                case CredentialVerificationStatus.Revoked:
                    credential.Revoke();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(targetStatus));
            }
        }

        _fixture.DbContext.Credentials.Add(credential);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return credential.Id;
    }

    /// <summary>
    /// A credential whose status is <see cref="CredentialVerificationStatus.Verified"/> and whose expiry date
    /// is whatever the caller says — including the past. <see cref="CreateCredentialWithStatus"/> cannot
    /// express that: it hardcodes an expiry of 2030-01-01, which is exactly why nothing covered a lapsed
    /// credential that still says Verified until HIS-241.
    /// </summary>
    private Guid CreateVerifiedCredentialExpiringOn(Guid employeeId, DateOnly expiry)
    {
        var credential = Credential.Create(
            employeeId, CredentialCategory.ProfessionalLicense, $"LIC-{Guid.NewGuid():N}", "Ministry of Health",
            null, expiry.AddYears(-2), expiry, null, null);

        credential.SubmitForVerification();
        credential.MarkVerified("QA Officer", DateTimeOffset.UtcNow, "Manual", "Registry", true);

        _fixture.DbContext.Credentials.Add(credential);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return credential.Id;
    }

    private Guid CreateEmployeeCompetencyWithStatus(Guid employeeId, CompetencyAssessmentResult status)
    {
        var competency = Competency.Create("VENT", "Ventilator Management", null, CompetencyType.Clinical);
        var employeeCompetency = EmployeeCompetency.Create(employeeId, competency.Id);
        employeeCompetency.ApplyAssessment(status, CompetencyLevel.Expert, DateTimeOffset.UtcNow, new DateOnly(2027, 1, 1), null);

        _fixture.DbContext.AddRange(competency, employeeCompetency);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return competency.Id;
    }

    private async Task<List<RosterConflict>> DetectAndGetConflictsOfTypeAsync(Guid periodId, RosterConflictType type)
    {
        var result = await RosterConflictDetector.DetectAsync(
            _fixture.UnitOfWork, _fixture.DbContext, new BusinessRuleEvaluationService(_fixture.DbContext, NullLogger<BusinessRuleEvaluationService>.Instance), new FakeDateTimeProvider(),
            periodId, CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.RosterConflicts.AsNoTracking()
            .Where(c => c.RosterPeriodId == periodId && c.Type == type)
            .ToListAsync(CancellationToken.None);
    }

    /// <summary>Seeds an active <c>"Credentialing.RequiredForJob"</c> rule mandating <paramref name="credentialCategory"/>
    /// for the job with the given code -- the same Business Rule Engine mechanism <c>GetJobCredentialRequirementsQueryHandler</c>
    /// evaluates in production.</summary>
    private void CreateJobCredentialRequirementRule(string jobCode, CredentialCategory credentialCategory)
    {
        var conditionJson = $$"""{"field": "Job.Code", "operator": "Equals", "value": "{{jobCode}}"}""";
        var actionsJson = $$"""[{"actionType": "RequireCredentialType", "value": "{{credentialCategory}}"}]""";

        var rule = BusinessRuleDefinition.Create(
            $"REQ-{Guid.NewGuid():N}", "Requires credential", GetJobCredentialRequirementsQueryHandler.RuleCategory,
            conditionJson, actionsJson, priority: 1, effectiveFrom: new DateOnly(2020, 1, 1), effectiveTo: null);
        rule.Activate();

        _fixture.DbContext.BusinessRuleDefinitions.Add(rule);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    // ---------- Understaffing ----------

    [Fact]
    public async Task DetectAsync_FewerQualifiedStaffThanRequired_RaisesUnderstaffingConflict()
    {
        var orgUnitId = CreateOrgUnit("OU-UNDER-POS");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);
        CreateRosterRequirement(orgUnitId, shiftId, minimumCount: 2);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-U1", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shiftId, date);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.Understaffing);

        var conflict = Assert.Single(conflicts);
        Assert.Equal(RosterConflictSeverity.Critical, conflict.Severity); // 1 of 2 required staff scheduled, not zero
    }

    [Fact]
    public async Task DetectAsync_ZeroQualifiedStaffScheduled_RaisesBlockingUnderstaffingConflict()
    {
        var orgUnitId = CreateOrgUnit("OU-UNDER-ZERO");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);
        CreateRosterRequirement(orgUnitId, shiftId, minimumCount: 2);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        // No RosterEntry at all for this shift/date -- the fully-unstaffed case.

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.Understaffing);

        var conflict = Assert.Single(conflicts);
        Assert.Equal(RosterConflictSeverity.Blocking, conflict.Severity);
    }

    [Fact]
    public async Task DetectAsync_FullyStaffedAgainstRequirement_RaisesNoUnderstaffingConflict()
    {
        var orgUnitId = CreateOrgUnit("OU-UNDER-OK");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);
        CreateRosterRequirement(orgUnitId, shiftId, minimumCount: 2);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employee1Id = CreateEmployee("EMP-OK1", orgUnitId);
        var employee2Id = CreateEmployee("EMP-OK2", orgUnitId);
        CreateRosterEntry(periodId, employee1Id, shiftId, date);
        CreateRosterEntry(periodId, employee2Id, shiftId, date);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.Understaffing);

        Assert.Empty(conflicts);
    }

    // ---------- Double Booking ----------

    [Fact]
    public async Task DetectAsync_SameEmployeeTwoShiftsSameDate_RaisesDoubleBookingForBothEntries()
    {
        var orgUnitId = CreateOrgUnit("OU-DBL-POS");
        var shift1Id = CreateShift("D1", new TimeOnly(7, 0), new TimeOnly(15, 0), false);
        var shift2Id = CreateShift("D2", new TimeOnly(15, 0), new TimeOnly(23, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-DBL", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shift1Id, date);
        CreateRosterEntry(periodId, employeeId, shift2Id, date);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.DoubleBooking);

        Assert.Equal(2, conflicts.Count); // one conflict row raised per double-booked entry
        Assert.All(conflicts, c => Assert.Equal(RosterConflictSeverity.Blocking, c.Severity));
    }

    [Fact]
    public async Task DetectAsync_TwoDifferentEmployeesSameShiftSameDate_RaisesNoDoubleBooking()
    {
        var orgUnitId = CreateOrgUnit("OU-DBL-OK");
        var shiftId = CreateShift("DAY", new TimeOnly(7, 0), new TimeOnly(15, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employee1Id = CreateEmployee("EMP-DOK1", orgUnitId);
        var employee2Id = CreateEmployee("EMP-DOK2", orgUnitId);
        CreateRosterEntry(periodId, employee1Id, shiftId, date);
        CreateRosterEntry(periodId, employee2Id, shiftId, date);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.DoubleBooking);

        Assert.Empty(conflicts);
    }

    // ---------- Rest Violation (boundary: exactly 11 hours) ----------

    [Fact]
    public async Task DetectAsync_ExactlyTenHours59MinutesRestBetweenShifts_RaisesRestViolation()
    {
        var orgUnitId = CreateOrgUnit("OU-REST-BAD");
        var eveningShiftId = CreateShift("EVE", new TimeOnly(14, 0), new TimeOnly(22, 0), false);
        // Starts at 08:59 the next day -> exactly 10h59m after the prior shift's 22:00 end. One minute short
        // of the 11-hour MinimumRestBetweenShifts threshold.
        var earlyMorningShiftId = CreateShift("EARLY", new TimeOnly(8, 59), new TimeOnly(16, 59), false);

        var day1 = new DateOnly(2026, 3, 2);
        var day2 = day1.AddDays(1);
        var periodId = CreateRosterPeriod(orgUnitId, day1, day2);
        var employeeId = CreateEmployee("EMP-REST-BAD", orgUnitId);
        CreateRosterEntry(periodId, employeeId, eveningShiftId, day1);
        CreateRosterEntry(periodId, employeeId, earlyMorningShiftId, day2);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.RestViolation);

        var conflict = Assert.Single(conflicts);
        Assert.Equal(RosterConflictSeverity.Critical, conflict.Severity);
        Assert.Contains(day2.ToString("yyyy-MM-dd"), conflict.Description);
    }

    [Fact]
    public async Task DetectAsync_ExactlyElevenHoursRestBetweenShifts_RaisesNoRestViolation()
    {
        var orgUnitId = CreateOrgUnit("OU-REST-OK");
        var eveningShiftId = CreateShift("EVE", new TimeOnly(14, 0), new TimeOnly(22, 0), false);
        // Starts at 09:00 the next day -> exactly 11h00m after the prior shift's 22:00 end -- right at (not
        // under) the MinimumRestBetweenShifts threshold, which the detector treats as compliant (rest < 11h,
        // not rest <= 11h, triggers a violation).
        var morningShiftId = CreateShift("MORN", new TimeOnly(9, 0), new TimeOnly(17, 0), false);

        var day1 = new DateOnly(2026, 3, 2);
        var day2 = day1.AddDays(1);
        var periodId = CreateRosterPeriod(orgUnitId, day1, day2);
        var employeeId = CreateEmployee("EMP-REST-OK", orgUnitId);
        CreateRosterEntry(periodId, employeeId, eveningShiftId, day1);
        CreateRosterEntry(periodId, employeeId, morningShiftId, day2);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.RestViolation);

        Assert.Empty(conflicts);
    }

    [Fact]
    public async Task DetectAsync_FacilitySpecificSchedulingPolicyWithShorterMinimumRest_HonorsThePolicyNotTheDefault()
    {
        // Same 10h59m gap the default-11h test above correctly flags as a violation -- proves the P2
        // gap-analysis fix (SchedulingPolicyResolver replacing the hardcoded 11-hour constant) actually
        // changes detector behavior end-to-end, not just in an isolated resolver unit test.
        var policy = SchedulingPolicy.Create(_facilityId, new DateOnly(2026, 1, 1), minimumRestHours: 10m, maxConsecutiveDays: 6);
        _fixture.DbContext.SchedulingPolicies.Add(policy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var orgUnitId = CreateOrgUnit("OU-REST-POLICY");
        var eveningShiftId = CreateShift("EVE", new TimeOnly(14, 0), new TimeOnly(22, 0), false);
        var earlyMorningShiftId = CreateShift("EARLY", new TimeOnly(8, 59), new TimeOnly(16, 59), false);

        var day1 = new DateOnly(2026, 3, 2);
        var day2 = day1.AddDays(1);
        var periodId = CreateRosterPeriod(orgUnitId, day1, day2);
        var employeeId = CreateEmployee("EMP-REST-POLICY", orgUnitId);
        CreateRosterEntry(periodId, employeeId, eveningShiftId, day1);
        CreateRosterEntry(periodId, employeeId, earlyMorningShiftId, day2);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.RestViolation);

        Assert.Empty(conflicts);
    }

    // ---------- Max Consecutive Shift Violation (boundary: 6 vs 7 consecutive days) ----------

    [Fact]
    public async Task DetectAsync_SevenConsecutiveScheduledDays_RaisesMaxConsecutiveShiftViolation()
    {
        var orgUnitId = CreateOrgUnit("OU-CONSEC-BAD");
        // An 8-hour day shift leaves 16 hours of rest between consecutive days -- comfortably clear of the
        // 11-hour rest threshold, so this scenario isolates the consecutive-days rule from the rest rule.
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var start = new DateOnly(2026, 3, 2);
        var end = start.AddDays(6); // 7 consecutive days: MaxConsecutiveDays (6) + 1
        var periodId = CreateRosterPeriod(orgUnitId, start, end);
        var employeeId = CreateEmployee("EMP-CONSEC-BAD", orgUnitId);

        for (var date = start; date <= end; date = date.AddDays(1))
            CreateRosterEntry(periodId, employeeId, shiftId, date);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.MaxConsecutiveShiftViolation);

        var conflict = Assert.Single(conflicts);
        Assert.Equal(RosterConflictSeverity.Warning, conflict.Severity);
        Assert.Contains("7 consecutive", conflict.Description);
    }

    [Fact]
    public async Task DetectAsync_SixConsecutiveScheduledDays_RaisesNoMaxConsecutiveShiftViolation()
    {
        var orgUnitId = CreateOrgUnit("OU-CONSEC-OK");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var start = new DateOnly(2026, 3, 2);
        var end = start.AddDays(5); // exactly 6 consecutive days -- at, not over, MaxConsecutiveDays
        var periodId = CreateRosterPeriod(orgUnitId, start, end);
        var employeeId = CreateEmployee("EMP-CONSEC-OK", orgUnitId);

        for (var date = start; date <= end; date = date.AddDays(1))
            CreateRosterEntry(periodId, employeeId, shiftId, date);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.MaxConsecutiveShiftViolation);

        Assert.Empty(conflicts);
    }

    // ---------- Expired Competency ----------

    [Fact]
    public async Task DetectAsync_ScheduledEmployeeWithExpiredCompetency_RaisesExpiredCompetencyConflict()
    {
        var orgUnitId = CreateOrgUnit("OU-COMP-BAD");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-COMP-BAD", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shiftId, date);
        CreateEmployeeCompetencyWithStatus(employeeId, CompetencyAssessmentResult.Expired);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.ExpiredCompetency);

        var conflict = Assert.Single(conflicts);
        Assert.Equal(RosterConflictSeverity.Warning, conflict.Severity);
        Assert.Equal(employeeId, conflict.EmployeeId);
    }

    [Fact]
    public async Task DetectAsync_ScheduledEmployeeWithCurrentCompetency_RaisesNoExpiredCompetencyConflict()
    {
        var orgUnitId = CreateOrgUnit("OU-COMP-OK");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-COMP-OK", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shiftId, date);
        CreateEmployeeCompetencyWithStatus(employeeId, CompetencyAssessmentResult.Competent);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.ExpiredCompetency);

        Assert.Empty(conflicts);
    }

    // ---------- Invalid Credential ----------

    [Fact]
    public async Task DetectAsync_ScheduledEmployeeWithExpiredCredentialNotMandatedByAnyRule_RaisesInformationalConflict()
    {
        // No "Credentialing.RequiredForJob" rule is configured for this job, so this credential -- however
        // expired -- isn't actually mandatory for the employee's role. Still worth flagging (spec 12.3), but
        // must not block roster publication.
        var orgUnitId = CreateOrgUnit("OU-CRED-BAD");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-CRED-BAD", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shiftId, date);
        CreateCredentialWithStatus(employeeId, CredentialVerificationStatus.Expired);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.InvalidCredential);

        var conflict = Assert.Single(conflicts);
        Assert.Equal(RosterConflictSeverity.Information, conflict.Severity);
        Assert.Equal(employeeId, conflict.EmployeeId);
    }

    [Fact]
    public async Task DetectAsync_ScheduledEmployeeMissingAMandatoryCredential_RaisesBlockingConflict()
    {
        // Covers the P0 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md)
        // that expired/invalid mandatory credentials were never hard-blocked -- only ever an informational
        // flag. A "Credentialing.RequiredForJob" rule now makes ProfessionalLicense mandatory for this job,
        // and the employee's only credential in that category is expired -- PublishRosterPeriodCommandHandler
        // already refuses to publish while any unresolved Blocking conflict exists, so this is what actually
        // stops an expired-license clinician from being scheduled.
        CreateJobCredentialRequirementRule("ICU-RN", CredentialCategory.ProfessionalLicense);

        var orgUnitId = CreateOrgUnit("OU-CRED-MANDATORY");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-CRED-MANDATORY", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shiftId, date);
        CreateCredentialWithStatus(employeeId, CredentialVerificationStatus.Expired);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.InvalidCredential);

        var conflict = Assert.Single(conflicts);
        Assert.Equal(RosterConflictSeverity.Blocking, conflict.Severity);
        Assert.Equal(employeeId, conflict.EmployeeId);
    }

    [Fact]
    public async Task DetectAsync_ScheduledEmployeeWithVerifiedMandatoryCredential_RaisesNoInvalidCredentialConflict()
    {
        CreateJobCredentialRequirementRule("ICU-RN", CredentialCategory.ProfessionalLicense);

        var orgUnitId = CreateOrgUnit("OU-CRED-MANDATORY-OK");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-CRED-MANDATORY-OK", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shiftId, date);
        CreateCredentialWithStatus(employeeId, CredentialVerificationStatus.Verified);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.InvalidCredential);

        Assert.Empty(conflicts);
    }

    [Fact]
    public async Task DetectAsync_ScheduledEmployeeWithVerifiedCredential_RaisesNoInvalidCredentialConflict()
    {
        var orgUnitId = CreateOrgUnit("OU-CRED-OK");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-CRED-OK", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shiftId, date);
        CreateCredentialWithStatus(employeeId, CredentialVerificationStatus.Verified);

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.InvalidCredential);

        Assert.Empty(conflicts);
    }

    [Fact]
    public async Task DetectAsync_CredentialLapsedByDateWhileStillSayingVerified_RaisesTheInformationalConflict()
    {
        // HIS-241, scope 2. The informational branch listed credentials whose STATUS was
        // Expired/Suspended/Revoked and never compared ExpiryDate -- so it reported the credentials somebody
        // had already noticed and pressed a button about, and stayed silent about the ones nobody had.
        // CredentialVerificationStatus.Expired is only ever set by hand from CredentialsController.
        var orgUnitId = CreateOrgUnit("OU-CRED-LAPSED");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-CRED-LAPSED", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shiftId, date);

        CreateVerifiedCredentialExpiringOn(employeeId, DateOnly.FromDateTime(DateTime.UtcNow.Date).AddDays(-30));

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.InvalidCredential);

        var conflict = Assert.Single(conflicts);

        // Informational, not blocking: this credential is not mandatory for the job, and the severity
        // boundary is untouched by HIS-241.
        Assert.Equal(RosterConflictSeverity.Information, conflict.Severity);

        // The message names WHICH of the two kinds it is, and the second half is HR's cue to mark it
        // expired -- the only way that status ever changes.
        Assert.Contains("expired on", conflict.Description, StringComparison.Ordinal);
        Assert.Contains("still recorded as Verified", conflict.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DetectAsync_MandatoryCredentialLapsedByDate_IsBlockingOnly_AndNeverAlsoInformational()
    {
        // The reason the widening above is safe, and the comment that made it worth checking: the
        // informational branch "excludes categories already reported above to avoid a contradictory
        // Blocking+Information pair for the same underlying gap". That exclusion is by CATEGORY across every
        // required category of the employee, so a date-lapsed MANDATORY credential is skipped there and
        // reported once, as Blocking -- which is what this asserts. Widening the query by date could have
        // reintroduced exactly the pair the comment guards against, and does not.
        CreateJobCredentialRequirementRule("ICU-RN", CredentialCategory.ProfessionalLicense);

        var orgUnitId = CreateOrgUnit("OU-CRED-LAPSED-MANDATORY");
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0), false);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(orgUnitId, date, date);
        var employeeId = CreateEmployee("EMP-CRED-LAPSED-MANDATORY", orgUnitId);
        CreateRosterEntry(periodId, employeeId, shiftId, date);

        CreateVerifiedCredentialExpiringOn(employeeId, DateOnly.FromDateTime(DateTime.UtcNow.Date).AddDays(-1));

        var conflicts = await DetectAndGetConflictsOfTypeAsync(periodId, RosterConflictType.InvalidCredential);

        var conflict = Assert.Single(conflicts);
        Assert.Equal(RosterConflictSeverity.Blocking, conflict.Severity);
    }

    public void Dispose() => _fixture.Dispose();
}
