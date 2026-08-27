using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class OffboardingCaseTests
{
    private static readonly DateOnly NoticeDate = new(2026, 1, 1);
    private static readonly DateOnly LastWorkingDate = new(2026, 1, 31);

    [Fact]
    public void Create_Valid_StartsInitiated()
    {
        var @case = CreateValidCase();

        Assert.Equal(OffboardingCaseStatus.Initiated, @case.Status);
    }

    [Fact]
    public void Create_WithLastWorkingDateBeforeNoticeDate_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            OffboardingCase.Create(Guid.NewGuid(), TerminationReason.Resignation, LastWorkingDate, NoticeDate, "HR"));
    }

    [Fact]
    public void Create_WithEmptyInitiatedBy_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            OffboardingCase.Create(Guid.NewGuid(), TerminationReason.Resignation, NoticeDate, LastWorkingDate, " "));
    }

    [Fact]
    public void AcknowledgeByManager_FromInitiated_MovesToManagerAcknowledged()
    {
        var @case = CreateValidCase();

        @case.AcknowledgeByManager();

        Assert.Equal(OffboardingCaseStatus.ManagerAcknowledged, @case.Status);
    }

    [Fact]
    public void AcknowledgeByManager_WhenNotInitiated_Throws()
    {
        var @case = CreateValidCase();
        @case.AcknowledgeByManager();

        Assert.Throws<InvalidOperationException>(() => @case.AcknowledgeByManager());
    }

    [Fact]
    public void CompleteHrReview_BeforeAcknowledged_Throws()
    {
        var @case = CreateValidCase();

        Assert.Throws<InvalidOperationException>(() => @case.CompleteHrReview());
    }

    [Fact]
    public void CompleteHrReview_AfterAcknowledged_MovesToHrReviewed()
    {
        var @case = AcknowledgedCase();

        @case.CompleteHrReview();

        Assert.Equal(OffboardingCaseStatus.HrReviewed, @case.Status);
    }

    [Fact]
    public void StartClearance_BeforeHrReviewed_Throws()
    {
        var @case = AcknowledgedCase();

        Assert.Throws<InvalidOperationException>(() => @case.StartClearance());
    }

    [Fact]
    public void StartClearance_AfterHrReviewed_MovesToClearanceInProgress()
    {
        var @case = HrReviewedCase();

        @case.StartClearance();

        Assert.Equal(OffboardingCaseStatus.ClearanceInProgress, @case.Status);
    }

    [Fact]
    public void CompleteClearanceStage_WithOpenClearances_Throws()
    {
        var @case = ClearanceInProgressCase();

        Assert.Throws<InvalidOperationException>(() => @case.CompleteClearanceStage(hasOpenClearances: true));
    }

    [Fact]
    public void CompleteClearanceStage_WithNoOpenClearances_MovesToClearanceComplete()
    {
        var @case = ClearanceInProgressCase();

        @case.CompleteClearanceStage(hasOpenClearances: false);

        Assert.Equal(OffboardingCaseStatus.ClearanceComplete, @case.Status);
    }

    [Fact]
    public void ApproveFinalSettlement_BeforeClearanceComplete_Throws()
    {
        var @case = ClearanceInProgressCase();

        Assert.Throws<InvalidOperationException>(() => @case.ApproveFinalSettlement(Guid.NewGuid()));
    }

    [Fact]
    public void ApproveFinalSettlement_WithEmptyRunId_Throws()
    {
        var @case = ClearanceCompleteCase();

        Assert.Throws<ArgumentException>(() => @case.ApproveFinalSettlement(Guid.Empty));
    }

    [Fact]
    public void ApproveFinalSettlement_AfterClearanceComplete_MovesToFinalSettlementApproved()
    {
        var @case = ClearanceCompleteCase();
        var runId = Guid.NewGuid();

        @case.ApproveFinalSettlement(runId);

        Assert.Equal(OffboardingCaseStatus.FinalSettlementApproved, @case.Status);
        Assert.Equal(runId, @case.FinalSettlementPayrollRunId);
    }

    [Fact]
    public void Close_BeforeFinalSettlementApproved_Throws()
    {
        var @case = ClearanceCompleteCase();

        Assert.Throws<InvalidOperationException>(() => @case.Close(true, null, null, false, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_WithOpenClearances_Throws()
    {
        var @case = FinalSettlementApprovedCase();

        Assert.Throws<InvalidOperationException>(() => @case.Close(true, null, null, true, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_WithNoOpenClearances_MovesToClosedAndRecordsRehireEligibility()
    {
        var @case = FinalSettlementApprovedCase();

        @case.Close(false, "Poor performance", "All clear", false, DateTimeOffset.UtcNow);

        Assert.Equal(OffboardingCaseStatus.Closed, @case.Status);
        Assert.False(@case.RehireEligible);
        Assert.Equal("Poor performance", @case.RehireNotes);
    }

    [Fact]
    public void RecordExitInterview_SetsCompletedAndNotes()
    {
        var @case = CreateValidCase();

        @case.RecordExitInterview("Manager was supportive", "Positive", "Fair", "Wanted more growth", true, "Left on good terms");

        Assert.True(@case.ExitInterviewCompleted);
        Assert.Equal("Manager was supportive", @case.ExitInterviewManagerFeedback);
        Assert.Equal("Positive", @case.ExitInterviewWorkEnvironmentFeedback);
        Assert.Equal("Fair", @case.ExitInterviewCompensationFeedback);
        Assert.Equal("Wanted more growth", @case.ExitInterviewCareerFeedback);
        Assert.True(@case.ExitInterviewRehireRecommended);
        Assert.Equal("Left on good terms", @case.ExitInterviewNotes);
    }

    [Fact]
    public void RecordExitInterview_OnClosedCase_Throws()
    {
        var @case = FinalSettlementApprovedCase();
        @case.Close(true, null, null, false, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => @case.RecordExitInterview(null, null, null, null, null, null));
    }

    [Fact]
    public void RecordKnowledgeTransfer_SetsCompletedAndNotes()
    {
        var @case = CreateValidCase();

        @case.RecordKnowledgeTransfer("Handed off to successor");

        Assert.True(@case.KnowledgeTransferCompleted);
        Assert.Equal("Handed off to successor", @case.KnowledgeTransferNotes);
    }

    [Fact]
    public void MarkExperienceCertificateIssued_SetsFlag()
    {
        var @case = CreateValidCase();

        @case.MarkExperienceCertificateIssued();

        Assert.True(@case.ExperienceCertificateIssued);
    }

    private static OffboardingCase CreateValidCase() =>
        OffboardingCase.Create(Guid.NewGuid(), TerminationReason.Resignation, NoticeDate, LastWorkingDate, "HR Manager");

    private static OffboardingCase AcknowledgedCase()
    {
        var @case = CreateValidCase();
        @case.AcknowledgeByManager();
        return @case;
    }

    private static OffboardingCase HrReviewedCase()
    {
        var @case = AcknowledgedCase();
        @case.CompleteHrReview();
        return @case;
    }

    private static OffboardingCase ClearanceInProgressCase()
    {
        var @case = HrReviewedCase();
        @case.StartClearance();
        return @case;
    }

    private static OffboardingCase ClearanceCompleteCase()
    {
        var @case = ClearanceInProgressCase();
        @case.CompleteClearanceStage(hasOpenClearances: false);
        return @case;
    }

    private static OffboardingCase FinalSettlementApprovedCase()
    {
        var @case = ClearanceCompleteCase();
        @case.ApproveFinalSettlement(Guid.NewGuid());
        return @case;
    }
}
