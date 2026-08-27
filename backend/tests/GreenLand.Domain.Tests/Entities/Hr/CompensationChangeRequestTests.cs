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
    public void SubmitForApproval_MovesToPending()
    {
        var request = CreateValidRequest();

        request.SubmitForApproval();

        Assert.Equal(CompensationRequestStatus.Pending, request.Status);
    }

    [Fact]
    public void SubmitForApproval_FromReturnedForModification_MovesToPending()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();
        request.MarkReturnedForModification("Please add more justification");

        request.SubmitForApproval();

        Assert.Equal(CompensationRequestStatus.Pending, request.Status);
    }

    [Fact]
    public void SubmitForApproval_WhenNotDraftOrReturned_Throws()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();

        Assert.Throws<InvalidOperationException>(() => request.SubmitForApproval());
    }

    [Fact]
    public void MarkApproved_WhilePending_ApprovesTheRequest()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();

        request.MarkApproved();

        Assert.Equal(CompensationRequestStatus.Approved, request.Status);
    }

    [Fact]
    public void MarkApproved_WhenNotPending_Throws()
    {
        var request = CreateValidRequest();

        Assert.Throws<InvalidOperationException>(() => request.MarkApproved());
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
        request.MarkApproved();

        var contractId = Guid.NewGuid();
        request.LinkResultingContract(contractId);

        Assert.Equal(contractId, request.ResultingContractId);
    }

    [Fact]
    public void MarkRejected_WhilePending_SetsRejectionReason()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();

        request.MarkRejected("Over budget");

        Assert.Equal(CompensationRequestStatus.Rejected, request.Status);
        Assert.Equal("Over budget", request.RejectionReason);
    }

    [Fact]
    public void MarkReturnedForModification_WhilePending_SetsStatusAndReason()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();

        request.MarkReturnedForModification("Please revise the justification");

        Assert.Equal(CompensationRequestStatus.ReturnedForModification, request.Status);
        Assert.Equal("Please revise the justification", request.RejectionReason);
    }

    [Fact]
    public void Revise_WhileReturnedForModification_ResetsToDraft()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();
        request.MarkReturnedForModification("Please revise the justification");

        request.Revise(3400m, DateOnly.FromDateTime(DateTime.UtcNow), "Updated justification", 90m, null);

        Assert.Equal(CompensationRequestStatus.Draft, request.Status);
        Assert.Equal(3400m, request.ProposedSalary);
        Assert.Null(request.RejectionReason);
    }

    [Fact]
    public void Revise_WhenPending_Throws()
    {
        var request = CreateValidRequest();
        request.SubmitForApproval();

        Assert.Throws<InvalidOperationException>(() => request.Revise(3400m, DateOnly.FromDateTime(DateTime.UtcNow), null, null, null));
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
        request.MarkApproved();

        Assert.Throws<InvalidOperationException>(() => request.Cancel(null));
    }

    private static CompensationChangeRequest CreateValidRequest() => CompensationChangeRequest.Create(
        Guid.NewGuid(), CompensationChangeType.Merit, 3000m, 3300m, DateOnly.FromDateTime(DateTime.UtcNow), "Strong performance", 85m, null);
}
