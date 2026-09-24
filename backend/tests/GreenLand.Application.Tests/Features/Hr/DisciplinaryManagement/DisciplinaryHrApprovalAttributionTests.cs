using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ApproveDisciplinaryActionByHr;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.ListDisciplinaryActions;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.DisciplinaryManagement;

/// <summary>
/// The rows a disciplinary approval needs under it. SQLite enforces foreign keys in
/// <see cref="SqliteInMemoryFixture"/>, and a <see cref="DisciplinaryCase"/> points at an
/// <see cref="Employee"/>, which points at a <see cref="Position"/> — hence the org chain rather than a
/// bare id. Shared by both classes below so the two fixtures seed identically.
/// </summary>
internal static class DisciplinaryApprovalSeed
{
    public static Guid SeedEmployee(ApplicationDbContext dbContext)
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Administration");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Records", OrgUnitType.Department);
        var job = Job.Create("CLERK", "Records Clerk", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Rana", "Haddad"), Gender.Female, new DateOnly(1992, 4, 3),
            new DateOnly(2019, 6, 1), EmployeeType.FullTime, position.Id, 1.0m);

        dbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        dbContext.SaveChanges();
        dbContext.ChangeTracker.Clear();

        return employee.Id;
    }

    /// <summary>A second employee, so a test can show the signatory tracks the case rather than being a
    /// constant (HIS-189). Reuses the org chain the first one seeded.</summary>
    public static Guid SeedSecondEmployee(ApplicationDbContext dbContext)
    {
        var positionId = dbContext.Positions.Select(p => p.Id).First();

        var employee = Employee.Create(
            "EMP2", PersonName.Create("Omar", "Khalil"), Gender.Male, new DateOnly(1988, 2, 9),
            new DateOnly(2018, 3, 1), EmployeeType.FullTime, positionId, 1.0m);

        dbContext.Add(employee);
        dbContext.SaveChanges();
        dbContext.ChangeTracker.Clear();

        return employee.Id;
    }

    public static Guid SeedProposedAction(ApplicationDbContext dbContext, Guid employeeId)
    {
        var disciplinaryCase = DisciplinaryCase.Create(
            employeeId, "Line Manager", new DateOnly(2026, 3, 1), "Repeated lateness", DisciplinarySeverity.Minor);

        var action = DisciplinaryAction.Create(
            disciplinaryCase.Id, DisciplinaryActionType.WrittenWarning, "Written warning for tardiness", null, null);

        dbContext.AddRange(disciplinaryCase, action);
        dbContext.SaveChanges();
        dbContext.ChangeTracker.Clear();

        return action.Id;
    }
}

/// <summary>
/// First Application-layer coverage of HR sign-off on a disciplinary action (HIS-179).
///
/// <para>
/// <b>What was wrong.</b> <c>ApproveDisciplinaryActionByHrCommand</c> carried
/// <c>string ApprovedBy</c> and the handler passed it to the entity unchanged, so <b>any caller holding
/// <c>hr:disciplinary:write</c> could record any person as the HR approver</b> — and the audit row would
/// say so. Not a missing field: a supplied one, which is the worse half of the same problem, because the
/// record is not empty, it is confidently wrong.
/// </para>
///
/// <para>
/// <b>Why these tests are written as two callers rather than as "the old shape no longer compiles".</b>
/// Removing a parameter is trivially provable and proves almost nothing — a handler could take the caller
/// from the wrong place, or from a field it caches, and still compile. Approving as <b>two different
/// authenticated users</b> and reading back <b>two different stored approvers</b> is the assertion that the
/// binding exists.
/// </para>
/// </summary>
public sealed class DisciplinaryHrApprovalAttributionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private readonly Guid _employeeId;

    public DisciplinaryHrApprovalAttributionTests() =>
        _employeeId = DisciplinaryApprovalSeed.SeedEmployee(_fixture.DbContext);

    private Guid SeedProposedAction() =>
        DisciplinaryApprovalSeed.SeedProposedAction(_fixture.DbContext, _employeeId);

    private ApproveDisciplinaryActionByHrCommandHandler HandlerFor(FakeCurrentUserService caller) =>
        new(_fixture.UnitOfWork, new FakeDateTimeProvider(), caller);

    private async Task<DisciplinaryAction> ReadBackAsync(Guid actionId)
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return await _fixture.DbContext.DisciplinaryActions.FindAsync(actionId)
               ?? throw new InvalidOperationException("The action under test disappeared.");
    }

    [Fact]
    public async Task TwoDifferentCallers_EachRecordThemselves_WhichIsTheBindingThisTaskExistsToProve()
    {
        var firstCaller = new FakeCurrentUserService { UserId = Guid.NewGuid() };
        var secondCaller = new FakeCurrentUserService { UserId = Guid.NewGuid() };

        var firstActionId = SeedProposedAction();
        var secondActionId = SeedProposedAction();

        Assert.True((await HandlerFor(firstCaller).Handle(
            new ApproveDisciplinaryActionByHrCommand(firstActionId), CancellationToken.None)).IsSuccess);

        Assert.True((await HandlerFor(secondCaller).Handle(
            new ApproveDisciplinaryActionByHrCommand(secondActionId), CancellationToken.None)).IsSuccess);

        var first = await ReadBackAsync(firstActionId);
        var second = await ReadBackAsync(secondActionId);

        Assert.Equal(firstCaller.UserId, first.HrApprovedByUserId);
        Assert.Equal(secondCaller.UserId, second.HrApprovedByUserId);

        // Stated separately from the two equalities above: a handler that stored a constant, or the same
        // cached caller twice, would satisfy one of them by accident.
        Assert.NotEqual(first.HrApprovedByUserId, second.HrApprovedByUserId);

        // The legacy name column is not written -- an approved row now carries an id and nothing else, so a
        // reader can tell a HIS-179 approval from a pre-HIS-179 one by which field is populated.
        Assert.Null(first.HrApprovedBy);
        Assert.Equal(DisciplinaryActionStatus.HrApproved, first.Status);
    }

    [Fact]
    public async Task AnUnauthenticatedCaller_IsRefused_RatherThanRecordedAsNobody()
    {
        // Not a reachable path through the pipeline -- it is the direct-Handle() case, which is exactly how
        // the twelve commands relying on ApproverIdentityBehavior can be bypassed. Refusing here means the
        // entity never sees Guid.Empty, and an unattributable approval cannot be written.
        var handler = HandlerFor(new FakeCurrentUserService { UserId = null, IsAuthenticated = false });
        var actionId = SeedProposedAction();

        var result = await handler.Handle(new ApproveDisciplinaryActionByHrCommand(actionId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("DisciplinaryAction.ApproverUnknown", result.FirstError.Code);

        var unchanged = await ReadBackAsync(actionId);
        Assert.Equal(DisciplinaryActionStatus.Proposed, unchanged.Status);
        Assert.Null(unchanged.HrApprovedByUserId);
    }

    [Fact]
    public async Task ApprovingAnActionThatIsNotProposed_IsStillRefused_BecauseThisTaskChangedWhoAndNotWhen()
    {
        var caller = new FakeCurrentUserService { UserId = Guid.NewGuid() };
        var actionId = SeedProposedAction();

        Assert.True((await HandlerFor(caller).Handle(
            new ApproveDisciplinaryActionByHrCommand(actionId), CancellationToken.None)).IsSuccess);

        var again = await HandlerFor(caller).Handle(
            new ApproveDisciplinaryActionByHrCommand(actionId), CancellationToken.None);

        Assert.True(again.IsFailure);
        Assert.Equal("DisciplinaryAction.NotProposed", again.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}

/// <summary>
/// The read side of the same change, on PostgreSQL.
///
/// <para>
/// <b>Why this one test needs a real server.</b> <c>ListDisciplinaryActionsQueryHandler</c> orders by
/// <c>CreatedAt</c>, a <see cref="DateTimeOffset"/>, and <b>SQLite cannot translate that into ORDER BY</b> —
/// the documented limitation <c>PostgresFixture</c> exists for. Storing the approver and never showing it
/// would leave the trail invisible to the only screen that reads these rows, so the projection is worth an
/// assertion rather than being left to the compiler.
/// </para>
/// </summary>
public class DisciplinaryHrApprovalReadSideTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();

    [RequiresPostgresFact]
    public async Task TheReadSideReturnsTheApprovingUser_SoTheTrailIsVisibleAndNotOnlyStored()
    {
        var employeeId = DisciplinaryApprovalSeed.SeedEmployee(_fixture.DbContext);
        var actionId = DisciplinaryApprovalSeed.SeedProposedAction(_fixture.DbContext, employeeId);
        var caller = new FakeCurrentUserService { UserId = Guid.NewGuid() };

        var approval = await new ApproveDisciplinaryActionByHrCommandHandler(
                _fixture.UnitOfWork, new FakeDateTimeProvider(), caller)
            .Handle(new ApproveDisciplinaryActionByHrCommand(actionId), CancellationToken.None);

        Assert.True(approval.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();
        var caseId = await _fixture.DbContext.DisciplinaryActions
            .Where(a => a.Id == actionId)
            .Select(a => a.CaseId)
            .SingleAsync();

        var result = await new ListDisciplinaryActionsQueryHandler(_fixture.DbContext)
            .Handle(new ListDisciplinaryActionsQuery(caseId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);

        Assert.Equal(caller.UserId, dto.HrApprovedByUserId);
        Assert.Null(dto.HrApprovedBy);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
