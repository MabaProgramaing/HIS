using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AcknowledgeDisciplinaryAction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.DisciplinaryManagement;

/// <summary>
/// An acknowledgement records <b>who signed</b> and <b>who wrote it down</b>, and they are not the same
/// person (HIS-189).
///
/// <para>
/// <b>Why this is not HIS-179's fix again.</b> That task bound the HR approver to the authenticated caller,
/// which was right because the approver <em>is</em> the caller. An acknowledgement is not. Read from the
/// code: the route is gated on <c>hr:disciplinary:write</c>, a permission only the Employee Relations role
/// holds and no employee-facing one; and no client calls it at all. <b>So the caller is HR transcribing a
/// signature taken on paper</b>, and binding the signatory to the caller would have recorded an HR officer
/// as having signed an employee's disciplinary action — worse than the typed name it replaced, because it
/// would look authoritative.
/// </para>
///
/// <para>
/// <b>The signatory is therefore derived, not supplied.</b> Only one person can acknowledge an action: the
/// employee the case is about. Taking it from the case makes a wrong signatory <em>unrepresentable</em>,
/// where accepting it from the request would only make it checkable.
/// </para>
/// </summary>
public sealed class DisciplinaryAcknowledgementAttributionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _employeeId;

    public DisciplinaryAcknowledgementAttributionTests() =>
        _employeeId = DisciplinaryApprovalSeed.SeedEmployee(_fixture.DbContext);

    /// <summary>An issued action, which is the only state an acknowledgement is allowed from.</summary>
    private async Task<Guid> SeedIssuedActionAsync()
    {
        var actionId = DisciplinaryApprovalSeed.SeedProposedAction(_fixture.DbContext, _employeeId);

        var action = await _fixture.DbContext.DisciplinaryActions.SingleAsync(a => a.Id == actionId);

        action.ApproveByHr(Guid.NewGuid(), _clock.UtcNow);
        action.Issue(_clock.UtcNow);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return actionId;
    }

    private AcknowledgeDisciplinaryActionCommandHandler HandlerFor(FakeCurrentUserService caller) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, caller);

    private async Task<DisciplinaryAction> ReadBackAsync(Guid actionId)
    {
        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.DisciplinaryActions.AsNoTracking().SingleAsync(a => a.Id == actionId);
    }

    [Fact]
    public async Task TwoDifferentRecorders_AreEachRecordedAsThemselves_AndNeitherIsRecordedAsTheSignatory()
    {
        // HIS-179's standard, adapted: a handler could read the caller from the wrong place and still
        // compile, so two different authenticated users record two acknowledgements and both stored ids
        // are asserted individually.
        var firstRecorder = new FakeCurrentUserService { UserId = Guid.NewGuid() };
        var secondRecorder = new FakeCurrentUserService { UserId = Guid.NewGuid() };

        var firstActionId = await SeedIssuedActionAsync();
        var secondActionId = await SeedIssuedActionAsync();

        Assert.True((await HandlerFor(firstRecorder)
            .Handle(new AcknowledgeDisciplinaryActionCommand(firstActionId), CancellationToken.None)).IsSuccess);

        Assert.True((await HandlerFor(secondRecorder)
            .Handle(new AcknowledgeDisciplinaryActionCommand(secondActionId), CancellationToken.None)).IsSuccess);

        var first = await ReadBackAsync(firstActionId);
        var second = await ReadBackAsync(secondActionId);

        Assert.Equal(firstRecorder.UserId, first.AcknowledgementRecordedByUserId);
        Assert.Equal(secondRecorder.UserId, second.AcknowledgementRecordedByUserId);

        // Stated separately, because a handler storing a constant would satisfy one of the two above.
        Assert.NotEqual(first.AcknowledgementRecordedByUserId, second.AcknowledgementRecordedByUserId);

        // THE ASSERTION THIS TASK EXISTS FOR: the signatory is the employee, not whoever called. If the
        // obvious fix had been applied -- bind the signature to the caller, as HIS-179 did for the
        // approver -- these two would be equal and an HR officer would be on record as having signed.
        Assert.Equal(_employeeId, first.AcknowledgedByEmployeeId);
        Assert.Equal(_employeeId, second.AcknowledgedByEmployeeId);
        Assert.NotEqual(first.AcknowledgedByEmployeeId, first.AcknowledgementRecordedByUserId);
    }

    [Fact]
    public async Task TheSignatoryFollowsTheCase_SoTwoCasesRecordTwoDifferentEmployees()
    {
        // The other half of "derived, not supplied": the id is not a constant either, it tracks whichever
        // employee the case is about.
        var otherEmployeeId = DisciplinaryApprovalSeed.SeedSecondEmployee(_fixture.DbContext);

        var mineId = await SeedIssuedActionAsync();

        var theirCaseActionId = DisciplinaryApprovalSeed.SeedProposedAction(_fixture.DbContext, otherEmployeeId);
        var theirs = await _fixture.DbContext.DisciplinaryActions.SingleAsync(a => a.Id == theirCaseActionId);
        theirs.ApproveByHr(Guid.NewGuid(), _clock.UtcNow);
        theirs.Issue(_clock.UtcNow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var recorder = new FakeCurrentUserService { UserId = Guid.NewGuid() };

        Assert.True((await HandlerFor(recorder)
            .Handle(new AcknowledgeDisciplinaryActionCommand(mineId), CancellationToken.None)).IsSuccess);

        Assert.True((await HandlerFor(recorder)
            .Handle(new AcknowledgeDisciplinaryActionCommand(theirCaseActionId), CancellationToken.None)).IsSuccess);

        Assert.Equal(_employeeId, (await ReadBackAsync(mineId)).AcknowledgedByEmployeeId);
        Assert.Equal(otherEmployeeId, (await ReadBackAsync(theirCaseActionId)).AcknowledgedByEmployeeId);
    }

    [Fact]
    public async Task AnUnauthenticatedCaller_IsRefused_RatherThanRecordedAsNobody()
    {
        // The direct-Handle() case, which the pipeline would not allow: refusing here means the entity
        // never sees Guid.Empty and an unattributable acknowledgement cannot be written.
        var actionId = await SeedIssuedActionAsync();

        var result = await HandlerFor(new FakeCurrentUserService { UserId = null, IsAuthenticated = false })
            .Handle(new AcknowledgeDisciplinaryActionCommand(actionId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("DisciplinaryAction.RecorderUnknown", result.FirstError.Code);

        var unchanged = await ReadBackAsync(actionId);
        Assert.Null(unchanged.AcknowledgedAt);
        Assert.Null(unchanged.AcknowledgedByEmployeeId);
    }

    [Fact]
    public async Task TheIssuedAndNotAlreadyAcknowledgedPreconditions_AreUnchanged()
    {
        // This task changed WHO is recorded, not WHEN it may be recorded.
        var proposedOnly = DisciplinaryApprovalSeed.SeedProposedAction(_fixture.DbContext, _employeeId);
        var recorder = new FakeCurrentUserService { UserId = Guid.NewGuid() };

        var tooEarly = await HandlerFor(recorder)
            .Handle(new AcknowledgeDisciplinaryActionCommand(proposedOnly), CancellationToken.None);

        Assert.True(tooEarly.IsFailure);
        Assert.Equal("DisciplinaryAction.NotIssued", tooEarly.FirstError.Code);

        var issued = await SeedIssuedActionAsync();

        Assert.True((await HandlerFor(recorder)
            .Handle(new AcknowledgeDisciplinaryActionCommand(issued), CancellationToken.None)).IsSuccess);

        var again = await HandlerFor(recorder)
            .Handle(new AcknowledgeDisciplinaryActionCommand(issued), CancellationToken.None);

        Assert.True(again.IsFailure);
        Assert.Equal("DisciplinaryAction.AlreadyAcknowledged", again.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
