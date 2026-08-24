using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class CompensationChangeRequestTests
{
    [Fact]
    public void Create_WithProposedSalaryNotGreaterThanCurrent_Throws()
    {
        Assert.Throws<ArgumentException>(() => CompensationChangeRequest.Create(
            Guid.NewGuid(), CompensationChangeType.Merit, 3000m, 3000m, DateOnly.FromDateTime(DateTime.UtcNow), null, null, null));
    }

    [Fact]
    public void Create_WithOutOfRangePerformanceScore_Throws()
    {
        Assert.Throws<ArgumentException>(() => CompensationChangeRequest.Create(
            Guid.NewGuid(), CompensationChangeType.Merit, 3000m, 3300m, DateOnly.FromDateTime(DateTime.UtcNow), null, 150m, null));
    }

    [Fact]
    public void SubmitForApproval_MovesToPendingAtHrReview()
    {
        var request = CreateValidRequest();

        request.SubmitForApproval();

        Assert.Equal(CompensationRequestStatus.Pending, request.Status);
        Assert.Equal(CompensationApprovalStage.HrReview, request.CurrentStage);
    }

    [Fact]
    public void AdvanceApproval_FromHrReview_MovesToFinanceReview()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();

        request.AdvanceApproval();

        Assert.Equal(CompensationRequestStatus.Pending, request.Status);
        Assert.Equal(CompensationApprovalStage.FinanceReview, request.CurrentStage);
    }

    [Fact]
    public void AdvanceApproval_FromFinanceReview_ApprovesTheRequest()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();
        request.AdvanceApproval();

        request.AdvanceApproval();

        Assert.Equal(CompensationRequestStatus.Approved, request.Status);
        Assert.Null(request.CurrentStage);
    }

    [Fact]
    public void AdvanceApproval_WhenNotPending_Throws()
    {
        var request = CreateValidRequest();

        Assert.Throws<InvalidOperationException>(() => request.AdvanceApproval());
    }

    [Fact]
    public void LinkResultingContract_BeforeApproval_Throws()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();

        Assert.Throws<InvalidOperationException>(() => request.LinkResultingContract(Guid.NewGuid()));
    }

    [Fact]
    public void LinkResultingContract_AfterApproval_Succeeds()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();
        request.AdvanceApproval();
        request.AdvanceApproval();

        var contractId = Guid.NewGuid();
        request.LinkResultingContract(contractId);

        Assert.Equal(contractId, request.ResultingContractId);
    }

    [Fact]
    public void Reject_WhilePending_SetsRejectionReason()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();

        request.Reject("Over budget");

        Assert.Equal(CompensationRequestStatus.Rejected, request.Status);
        Assert.Equal("Over budget", request.RejectionReason);
        Assert.Null(request.CurrentStage);
    }

    [Fact]
    public void Cancel_WhileDraft_Succeeds()
    {
        var request = CreateValidRequest();

        request.Cancel("no longer needed");

        Assert.Equal(CompensationRequestStatus.Cancelled, request.Status);
    }

    [Fact]
    public void Cancel_AfterApproval_Throws()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();
        request.AdvanceApproval();
        request.AdvanceApproval();

        Assert.Throws<InvalidOperationException>(() => request.Cancel(null));
    }

    private static CompensationChangeRequest CreateValidRequest() => CompensationChangeRequest.Create(
        Guid.NewGuid(), CompensationChangeType.Merit, 3000m, 3300m, DateOnly.FromDateTime(DateTime.UtcNow), "Strong performance", 85m, null);
}
