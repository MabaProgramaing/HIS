using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetJobCredentialRequirements;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CreateShiftSwapRequest;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.ShiftMarketplace;

/// <summary>
/// Covers the P0 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md)
/// that shift swaps had zero eligibility validation despite <see cref="ShiftSwapRequest"/>'s own class doc
/// comment claiming it happens -- confirmed via grep to have had zero dedicated test coverage before this
/// file. <see cref="ShiftSwapEligibilityChecker"/> reuses the same building blocks
/// <see cref="Rostering.RosterConflictDetector"/> already uses for ordinary roster publishing (credential
/// compliance, the 11-hour minimum-rest rule) rather than a second, independent implementation.
/// </summary>
public sealed class CreateShiftSwapRequestEligibilityTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _orgUnitId;
    private readonly Guid _nurseJobId;
    private readonly Guid _receptionistJobId;

    public CreateShiftSwapRequestEligibilityTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var nurseJob = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var receptionistJob = Job.Create("RECEP", "Receptionist", jobFamily.Id);

        _fixture.DbContext.AddRange(organization, facility, orgUnit, jobFamily, nurseJob, receptionistJob);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _orgUnitId = orgUnit.Id;
        _nurseJobId = nurseJob.Id;
        _receptionistJobId = receptionistJob.Id;
    }

    private Guid CreateShift(string code, TimeOnly startTime, TimeOnly endTime)
    {
        var shift = Shift.Create(
            _facilityId, code, code, ShiftType.EightHour, startTime, endTime, crossesMidnight: false,
            breakMinutes: 30, gracePeriodMinutes: 10, minimumHours: 1m, maximumHours: 16m,
            nightWindowStart: null, nightWindowEnd: null);

        _fixture.DbContext.Shifts.Add(shift);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return shift.Id;
    }

    private Guid CreateEmployee(string code, Guid jobId)
    {
        var position = Position.Create($"POS-{code}", jobId, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            code, PersonName.Create("Test", code), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return employee.Id;
    }

    private Guid CreateRosterPeriod(DateOnly start, DateOnly end)
    {
        var period = RosterPeriod.Create(_orgUnitId, start, end);
        _fixture.DbContext.RosterPeriods.Add(period);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return period.Id;
    }

    private Guid CreateRosterEntry(Guid periodId, Guid? employeeId, Guid shiftId, DateOnly date)
    {
        var entry = RosterEntry.Create(periodId, employeeId, shiftId, date, null);
        _fixture.DbContext.RosterEntries.Add(entry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return entry.Id;
    }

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

    private Guid CreateCredentialWithStatus(Guid employeeId, CredentialVerificationStatus targetStatus)
    {
        var credential = Credential.Create(
            employeeId, CredentialCategory.ProfessionalLicense, $"LIC-{Guid.NewGuid():N}", "Ministry of Health",
            null, new DateOnly(2020, 1, 1), new DateOnly(2030, 1, 1), null, null);

        if (targetStatus != CredentialVerificationStatus.Draft)
        {
            credential.SubmitForVerification();
            credential.MarkVerified("QA Officer", DateTimeOffset.UtcNow, "Manual", "Registry", true);

            if (targetStatus == CredentialVerificationStatus.Expired)
                credential.MarkExpired();
        }

        _fixture.DbContext.Credentials.Add(credential);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return credential.Id;
    }

    private CreateShiftSwapRequestCommandHandler CreateHandler() => new(
        _fixture.UnitOfWork, _fixture.DbContext, new BusinessRuleEvaluationService(_fixture.DbContext, NullLogger<BusinessRuleEvaluationService>.Instance), new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_TargetHasADifferentJobThanTheRequester_IsRejected()
    {
        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(date, date);
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0));

        var requesterId = CreateEmployee("NURSE1", _nurseJobId);
        var targetId = CreateEmployee("RECEP1", _receptionistJobId);
        var requesterEntryId = CreateRosterEntry(periodId, requesterId, shiftId, date);

        var result = await CreateHandler().Handle(
            new CreateShiftSwapRequestCommand(ShiftSwapType.Offer, requesterId, requesterEntryId, targetId, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ShiftSwapRequest.JobMismatch", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_TargetMissingAMandatoryCredential_IsRejected()
    {
        CreateJobCredentialRequirementRule("ICU-RN", CredentialCategory.ProfessionalLicense);

        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(date, date);
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0));

        var requesterId = CreateEmployee("NURSE2", _nurseJobId);
        var targetId = CreateEmployee("NURSE3", _nurseJobId);
        var requesterEntryId = CreateRosterEntry(periodId, requesterId, shiftId, date);

        CreateCredentialWithStatus(targetId, CredentialVerificationStatus.Expired);

        var result = await CreateHandler().Handle(
            new CreateShiftSwapRequestCommand(ShiftSwapType.Offer, requesterId, requesterEntryId, targetId, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ShiftSwapRequest.TargetNotCredentialCompliant", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_TargetWouldHaveInsufficientRest_IsRejected()
    {
        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(date.AddDays(-1), date.AddDays(1));
        var dayShiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0));
        var eveningShiftId = CreateShift("EVE", new TimeOnly(18, 0), new TimeOnly(22, 0));

        var requesterId = CreateEmployee("NURSE4", _nurseJobId);
        var targetId = CreateEmployee("NURSE5", _nurseJobId);
        var requesterEntryId = CreateRosterEntry(periodId, requesterId, dayShiftId, date);

        // The target already works an evening shift the day before (ends 22:00) -- taking over the
        // requester's 08:00 day shift leaves only 10 hours of rest, short of the 11-hour minimum.
        CreateRosterEntry(periodId, targetId, eveningShiftId, date.AddDays(-1));

        var result = await CreateHandler().Handle(
            new CreateShiftSwapRequestCommand(ShiftSwapType.Offer, requesterId, requesterEntryId, targetId, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ShiftSwapRequest.InsufficientRest", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_EligibleTarget_Succeeds()
    {
        var date = new DateOnly(2026, 3, 2);
        var periodId = CreateRosterPeriod(date, date);
        var shiftId = CreateShift("DAY", new TimeOnly(8, 0), new TimeOnly(16, 0));

        var requesterId = CreateEmployee("NURSE6", _nurseJobId);
        var targetId = CreateEmployee("NURSE7", _nurseJobId);
        var requesterEntryId = CreateRosterEntry(periodId, requesterId, shiftId, date);

        var result = await CreateHandler().Handle(
            new CreateShiftSwapRequestCommand(ShiftSwapType.Offer, requesterId, requesterEntryId, targetId, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    public void Dispose() => _fixture.Dispose();
}
