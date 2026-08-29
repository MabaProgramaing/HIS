using GreenLand.Application.Features.Hr.RecordRetentionCompliance.Queries.ListEmployeeFileRecordsPastRetention;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.RecordRetentionCompliance;

/// <summary>First test coverage for the spec §52 "anonymization-vs-legal-hold" compliance review list --
/// terminated employees whose file has passed the configured retention period and carry no active legal
/// hold. Nothing here auto-deletes; this is a read-only review list.</summary>
public sealed class ListEmployeeFileRecordsPastRetentionQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _positionId;

    public ListEmployeeFileRecordsPastRetentionQueryHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _positionId = position.Id;
    }

    private ListEmployeeFileRecordsPastRetentionQueryHandler CreateHandler(DateTimeOffset today) =>
        new(_fixture.DbContext, new MutableDateTimeProvider(today));

    private Guid CreateClosedOffboardingCase(string employeeCode, DateOnly lastWorkingDate)
    {
        var employee = Employee.Create(
            employeeCode, PersonName.Create("Test", employeeCode), Gender.Female, new DateOnly(1990, 1, 1),
            lastWorkingDate.AddYears(-10), EmployeeType.FullTime, _positionId, 1.0m);

        var assignment = EmploymentAssignment.Open(employee.Id, _positionId, null, 1.0m, employee.HireDate, null);

        var payrollRun = PayrollRun.Create($"PR-{employeeCode}", _facilityId, PayrollRunType.FinalSettlement, lastWorkingDate, lastWorkingDate, null);

        var offboarding = OffboardingCase.Create(employee.Id, TerminationReason.Resignation, lastWorkingDate.AddDays(-30), lastWorkingDate, "Manager");
        offboarding.AcknowledgeByManager();
        offboarding.CompleteHrReview();
        offboarding.StartClearance();
        offboarding.CompleteClearanceStage(hasOpenClearances: false);
        offboarding.ApproveFinalSettlement(payrollRun.Id);
        offboarding.Close(rehireEligible: true, rehireNotes: null, closureNotes: null, hasOpenClearances: false, closedAt: lastWorkingDate.ToDateTime(TimeOnly.MinValue));

        _fixture.DbContext.AddRange(employee, assignment, payrollRun, offboarding);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee.Id;
    }

    [Fact]
    public async Task Handle_NoRetentionPolicyConfigured_ReturnsEmpty()
    {
        CreateClosedOffboardingCase("EMP1", new DateOnly(2010, 1, 1));

        var result = await CreateHandler(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))
            .Handle(new ListEmployeeFileRecordsPastRetentionQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Handle_TerminatedLongAgoWithPolicyAndNoHold_IsReturned()
    {
        var employeeId = CreateClosedOffboardingCase("EMP1", new DateOnly(2010, 1, 1));
        _fixture.DbContext.RecordRetentionPolicies.Add(
            RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2020, 1, 1), 7));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))
            .Handle(new ListEmployeeFileRecordsPastRetentionQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var record = Assert.Single(result.Value);
        Assert.Equal(employeeId, record.EmployeeId);
        Assert.Equal(7, record.RetentionYears);
        Assert.Equal(new DateOnly(2017, 1, 1), record.RetentionExpiresOn);
    }

    [Fact]
    public async Task Handle_TerminatedRecently_NotYetPastRetention_IsExcluded()
    {
        CreateClosedOffboardingCase("EMP1", new DateOnly(2025, 1, 1));
        _fixture.DbContext.RecordRetentionPolicies.Add(
            RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2020, 1, 1), 7));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))
            .Handle(new ListEmployeeFileRecordsPastRetentionQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Handle_PastRetentionButUnderActiveLegalHold_IsExcluded()
    {
        var employeeId = CreateClosedOffboardingCase("EMP1", new DateOnly(2010, 1, 1));
        _fixture.DbContext.RecordRetentionPolicies.Add(
            RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2020, 1, 1), 7));
        _fixture.DbContext.LegalHolds.Add(
            LegalHold.Create(employeeId, "Pending litigation", null, Guid.NewGuid(), new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))
            .Handle(new ListEmployeeFileRecordsPastRetentionQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Handle_PastRetentionWithLiftedHold_IsReturned()
    {
        var employeeId = CreateClosedOffboardingCase("EMP1", new DateOnly(2010, 1, 1));
        _fixture.DbContext.RecordRetentionPolicies.Add(
            RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2020, 1, 1), 7));
        var hold = LegalHold.Create(employeeId, "Pending litigation", null, Guid.NewGuid(), new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        hold.Lift(Guid.NewGuid(), new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero));
        _fixture.DbContext.LegalHolds.Add(hold);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))
            .Handle(new ListEmployeeFileRecordsPastRetentionQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var record = Assert.Single(result.Value);
        Assert.Equal(employeeId, record.EmployeeId);
    }

    public void Dispose() => _fixture.Dispose();
}
