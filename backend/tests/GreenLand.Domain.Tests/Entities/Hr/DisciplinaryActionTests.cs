using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class DisciplinaryActionTests
{
    /// <summary>The approving user. A <see cref="Guid"/> rather than the "HR Lead" string these tests used
    /// before HIS-179 — the entity no longer has a member that could hold a typed-in name.</summary>
    private static readonly Guid HrApprover = Guid.NewGuid();

    /// <summary>The employee the case is about — the only person who can sign the action (HIS-189).</summary>
    private static readonly Guid Signatory = Guid.NewGuid();

    /// <summary>The HR user transcribing that signature, which is a different fact from giving it.</summary>
    private static readonly Guid Recorder = Guid.NewGuid();

    [Fact]
    public void Create_Suspension_WithoutDates_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            DisciplinaryAction.Create(Guid.NewGuid(), DisciplinaryActionType.Suspension, "3-day suspension", null, null));
    }

    [Fact]
    public void Create_Suspension_WithEndBeforeStart_Throws()
    {
        var start = new DateOnly(2026, 2, 10);
        var end = new DateOnly(2026, 2, 5);

        Assert.Throws<ArgumentException>(() =>
            DisciplinaryAction.Create(Guid.NewGuid(), DisciplinaryActionType.Suspension, "3-day suspension", start, end));
    }

    [Fact]
    public void Create_NonSuspension_WithDates_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            DisciplinaryAction.Create(Guid.NewGuid(), DisciplinaryActionType.WrittenWarning, "Written warning", new DateOnly(2026, 2, 1), null));
    }

    [Fact]
    public void Create_Valid_StartsProposed()
    {
        var action = CreateValidAction();

        Assert.Equal(DisciplinaryActionStatus.Proposed, action.Status);
    }

    [Fact]
    public void ApproveByHr_FromProposed_MovesToHrApprovedAndRecordsTheApprover()
    {
        var action = CreateValidAction();

        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);

        Assert.Equal(DisciplinaryActionStatus.HrApproved, action.Status);

        // The status assertion was the whole of this test before HIS-179, and a status says nothing about
        // who was recorded -- which is how an approver nobody authenticated survived here.
        Assert.Equal(HrApprover, action.HrApprovedByUserId);
        Assert.NotNull(action.HrApprovedAt);

        // Nothing writes the legacy name field any more; it exists so that rows approved before the change
        // stay attributable to the name that was typed.
        Assert.Null(action.HrApprovedBy);
    }

    [Fact]
    public void ApproveByHr_WithNoApprover_Throws()
    {
        var action = CreateValidAction();

        Assert.Throws<ArgumentException>(() => action.ApproveByHr(Guid.Empty, DateTimeOffset.UtcNow));
        Assert.Equal(DisciplinaryActionStatus.Proposed, action.Status);
    }

    [Fact]
    public void ApproveByHr_WhenAlreadyApproved_Throws()
    {
        var action = CreateValidAction();
        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RejectByHr_FromProposed_MovesToRejected()
    {
        var action = CreateValidAction();

        action.RejectByHr("Insufficient evidence");

        Assert.Equal(DisciplinaryActionStatus.Rejected, action.Status);
    }

    [Fact]
    public void Issue_BeforeHrApproval_Throws()
    {
        var action = CreateValidAction();

        Assert.Throws<InvalidOperationException>(() => action.Issue(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Issue_AfterHrApproval_MovesToIssued()
    {
        var action = CreateValidAction();
        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);

        action.Issue(DateTimeOffset.UtcNow);

        Assert.Equal(DisciplinaryActionStatus.Issued, action.Status);
    }

    [Fact]
    public void FileAppeal_BeforeIssued_Throws()
    {
        var action = CreateValidAction();
        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => action.FileAppeal("Disagree with severity", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void FileAppeal_AfterIssued_MovesToAppealed()
    {
        var action = CreateValidAction();
        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);
        action.Issue(DateTimeOffset.UtcNow);

        action.FileAppeal("Disagree with severity", DateTimeOffset.UtcNow);

        Assert.Equal(DisciplinaryActionStatus.Appealed, action.Status);
    }

    [Fact]
    public void ResolveAppeal_BeforeAppealFiled_Throws()
    {
        var action = CreateValidAction();
        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);
        action.Issue(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => action.ResolveAppeal(DisciplinaryAppealOutcome.Upheld, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ResolveAppeal_AfterAppealFiled_MovesToAppealResolved()
    {
        var action = CreateValidAction();
        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);
        action.Issue(DateTimeOffset.UtcNow);
        action.FileAppeal("Disagree with severity", DateTimeOffset.UtcNow);

        action.ResolveAppeal(DisciplinaryAppealOutcome.Modified, "Reduced to written warning", DateTimeOffset.UtcNow);

        Assert.Equal(DisciplinaryActionStatus.AppealResolved, action.Status);
    }

    [Theory]
    [InlineData(DisciplinaryActionStatus.Proposed, true)]
    [InlineData(DisciplinaryActionStatus.HrApproved, true)]
    [InlineData(DisciplinaryActionStatus.Appealed, true)]
    [InlineData(DisciplinaryActionStatus.Rejected, false)]
    [InlineData(DisciplinaryActionStatus.Issued, false)]
    [InlineData(DisciplinaryActionStatus.AppealResolved, false)]
    public void IsOpen_ReflectsStatus(DisciplinaryActionStatus status, bool expectedOpen)
    {
        var action = CreateValidAction();

        switch (status)
        {
            case DisciplinaryActionStatus.Proposed:
                break;
            case DisciplinaryActionStatus.HrApproved:
                action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);
                break;
            case DisciplinaryActionStatus.Rejected:
                action.RejectByHr("No basis");
                break;
            case DisciplinaryActionStatus.Issued:
                action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);
                action.Issue(DateTimeOffset.UtcNow);
                break;
            case DisciplinaryActionStatus.Appealed:
                action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);
                action.Issue(DateTimeOffset.UtcNow);
                action.FileAppeal("Disagree", DateTimeOffset.UtcNow);
                break;
            case DisciplinaryActionStatus.AppealResolved:
                action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);
                action.Issue(DateTimeOffset.UtcNow);
                action.FileAppeal("Disagree", DateTimeOffset.UtcNow);
                action.ResolveAppeal(DisciplinaryAppealOutcome.Upheld, null, DateTimeOffset.UtcNow);
                break;
        }

        Assert.Equal(expectedOpen, action.IsOpen);
    }

    [Fact]
    public void AcknowledgeByEmployee_BeforeIssued_Throws()
    {
        var action = CreateValidAction();
        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => action.AcknowledgeByEmployee(Signatory, Recorder, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void AcknowledgeByEmployee_AfterIssued_SetsAcknowledgedByAndAt()
    {
        var action = CreateValidAction();
        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);
        action.Issue(DateTimeOffset.UtcNow);

        action.AcknowledgeByEmployee(Signatory, Recorder, DateTimeOffset.UtcNow);

        // Two facts, not one: who signed and who wrote it down. Before HIS-189 this asserted a typed
        // string, which recorded neither in a form anything could join to a person.
        Assert.Equal(Signatory, action.AcknowledgedByEmployeeId);
        Assert.Equal(Recorder, action.AcknowledgementRecordedByUserId);
        Assert.NotNull(action.AcknowledgedAt);

        // The legacy name column is not written; it exists so rows signed before the change stay
        // readable, which is the same choice HIS-179 made for the HR approver.
        Assert.Null(action.AcknowledgedBy);
    }

    [Fact]
    public void AcknowledgeByEmployee_WhenAlreadyAcknowledged_Throws()
    {
        var action = CreateValidAction();
        action.ApproveByHr(HrApprover, DateTimeOffset.UtcNow);
        action.Issue(DateTimeOffset.UtcNow);
        action.AcknowledgeByEmployee(Signatory, Recorder, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => action.AcknowledgeByEmployee(Signatory, Recorder, DateTimeOffset.UtcNow));
    }

    private static DisciplinaryAction CreateValidAction() =>
        DisciplinaryAction.Create(Guid.NewGuid(), DisciplinaryActionType.WrittenWarning, "Written warning for tardiness", null, null);
}
