using GreenLand.Application.Features.Hr.ResignationRequests.Commands.AcknowledgeResignationRequest;
using GreenLand.Application.Features.Hr.ResignationRequests.Commands.CreateResignationRequest;
using GreenLand.Application.Features.Hr.ResignationRequests.Commands.ProcessResignationRequest;
using GreenLand.Application.Features.Hr.ResignationRequests.Commands.RejectResignationRequest;
using GreenLand.Application.Features.Hr.ResignationRequests.Queries.ListResignationRequests;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.ResignationRequests;

/// <summary>
/// P1 gap-analysis finding (spec §15.3/§15.1): "Resignation" was genuinely absent as a request type --
/// only HR-initiated OffboardingCase existed, with no employee-submitted concept at all. Covers the full
/// Submit -> Acknowledge -> Process -> real OffboardingCase lifecycle, first-ever coverage for all four
/// handlers.
/// </summary>
public sealed class ResignationRequestLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _employeeId;

    public ResignationRequestLifecycleTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-RESIGN", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "RESIGN-EMP", PersonName.Create("Test", "Resign"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
    }

    [Fact]
    public async Task Handle_FullLifecycle_SubmitAcknowledgeProcess_CreatesRealOffboardingCase()
    {
        var lastWorkingDate = DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date).AddMonths(2);
        var createHandler = new CreateResignationRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var createResult = await createHandler.Handle(
            new CreateResignationRequestCommand(_employeeId, lastWorkingDate, "Relocating"), CancellationToken.None);

        Assert.True(createResult.IsSuccess, createResult.IsFailure ? $"{createResult.FirstError.Code}: {createResult.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var acknowledgeHandler = new AcknowledgeResignationRequestCommandHandler(_fixture.UnitOfWork);
        var acknowledgeResult = await acknowledgeHandler.Handle(new AcknowledgeResignationRequestCommand(createResult.Value, "Noted."), CancellationToken.None);

        Assert.True(acknowledgeResult.IsSuccess, acknowledgeResult.IsFailure ? $"{acknowledgeResult.FirstError.Code}: {acknowledgeResult.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var processHandler = new ProcessResignationRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());
        var processResult = await processHandler.Handle(new ProcessResignationRequestCommand(createResult.Value), CancellationToken.None);

        Assert.True(processResult.IsSuccess, processResult.IsFailure ? $"{processResult.FirstError.Code}: {processResult.FirstError.Message}" : null);

        var offboardingCase = _fixture.DbContext.OffboardingCases.Single(c => c.Id == processResult.Value);
        Assert.Equal(_employeeId, offboardingCase.EmployeeId);
        Assert.Equal(TerminationReason.Resignation, offboardingCase.TerminationReason);
        Assert.Equal(lastWorkingDate, offboardingCase.LastWorkingDate);

        var reloadedRequest = _fixture.DbContext.ResignationRequests.Single(r => r.Id == createResult.Value);
        Assert.Equal(ResignationRequestStatus.Processed, reloadedRequest.Status);
        Assert.Equal(offboardingCase.Id, reloadedRequest.OffboardingCaseId);
    }

    [Fact]
    public async Task Handle_Reject_SetsStatusRejected()
    {
        var createHandler = new CreateResignationRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var createResult = await createHandler.Handle(
            new CreateResignationRequestCommand(_employeeId, new DateOnly(2026, 6, 30), null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var rejectHandler = new RejectResignationRequestCommandHandler(_fixture.UnitOfWork);
        var rejectResult = await rejectHandler.Handle(new RejectResignationRequestCommand(createResult.Value, "Please reconsider."), CancellationToken.None);

        Assert.True(rejectResult.IsSuccess, rejectResult.IsFailure ? $"{rejectResult.FirstError.Code}: {rejectResult.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.ResignationRequests.Single(r => r.Id == createResult.Value);
        Assert.Equal(ResignationRequestStatus.Rejected, reloaded.Status);
    }

    [Fact]
    public async Task Handle_DuplicateOpenRequest_Fails()
    {
        var createHandler = new CreateResignationRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var first = await createHandler.Handle(new CreateResignationRequestCommand(_employeeId, new DateOnly(2026, 6, 30), null), CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await createHandler.Handle(new CreateResignationRequestCommand(_employeeId, new DateOnly(2026, 7, 30), null), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("ResignationRequest.AlreadyOpen", second.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ProcessWithoutAcknowledgement_Fails()
    {
        var createHandler = new CreateResignationRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var createResult = await createHandler.Handle(new CreateResignationRequestCommand(_employeeId, new DateOnly(2026, 6, 30), null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var processHandler = new ProcessResignationRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());
        var processResult = await processHandler.Handle(new ProcessResignationRequestCommand(createResult.Value), CancellationToken.None);

        Assert.True(processResult.IsFailure);
        Assert.Equal("ResignationRequest.NotAcknowledged", processResult.FirstError.Code);
    }

    [Fact]
    public async Task ListQuery_FiltersByEmployeeAndStatus()
    {
        var createHandler = new CreateResignationRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var createResult = await createHandler.Handle(new CreateResignationRequestCommand(_employeeId, new DateOnly(2026, 6, 30), null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var listHandler = new ListResignationRequestsQueryHandler(_fixture.DbContext);
        var result = await listHandler.Handle(new ListResignationRequestsQuery(_employeeId, ResignationRequestStatus.Submitted), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        var entry = Assert.Single(result.Value);
        Assert.Equal(createResult.Value, entry.Id);
        Assert.Equal("Test Resign", entry.EmployeeName);
    }

    public void Dispose() => _fixture.Dispose();
}
