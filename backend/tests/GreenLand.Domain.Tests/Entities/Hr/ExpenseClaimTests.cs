using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class ExpenseClaimTests
{
    [Fact]
    public void SubmitForApproval_WithNoLines_Throws()
    {
        var claim = ExpenseClaim.Create(Guid.NewGuid(), "EXP-1", "USD", null);

        Assert.Throws<InvalidOperationException>(() => claim.SubmitForApproval());
    }

    [Fact]
    public void SubmitForApproval_WithLines_MovesToManagerReview()
    {
        var claim = CreateClaimWithTotal(500m);

        claim.SubmitForApproval();

        Assert.Equal(ExpenseClaimStatus.Pending, claim.Status);
        Assert.Equal(ExpenseApprovalStage.ManagerReview, claim.CurrentStage);
    }

    [Fact]
    public void AdvanceApproval_FromManagerReview_MovesToFinanceReview()
    {
        var claim = CreateClaimWithTotal(500m);
        claim.SubmitForApproval();

        claim.AdvanceApproval();

        Assert.Equal(ExpenseClaimStatus.Pending, claim.Status);
        Assert.Equal(ExpenseApprovalStage.FinanceReview, claim.CurrentStage);
    }

    [Fact]
    public void AdvanceApproval_FromFinanceReview_ApprovesTheClaim()
    {
        var claim = CreateClaimWithTotal(500m);
        claim.SubmitForApproval();
        claim.AdvanceApproval();

        claim.AdvanceApproval();

        Assert.Equal(ExpenseClaimStatus.Approved, claim.Status);
        Assert.Null(claim.CurrentStage);
    }

    [Fact]
    public void MarkReimbursed_BeforeApproval_Throws()
    {
        var claim = CreateClaimWithTotal(500m);

        Assert.Throws<InvalidOperationException>(() => claim.MarkReimbursed(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void MarkReimbursed_AfterApproval_SetsReimbursedStatus()
    {
        var claim = CreateClaimWithTotal(500m);
        claim.SubmitForApproval();
        claim.AdvanceApproval();
        claim.AdvanceApproval();

        var now = DateTimeOffset.UtcNow;
        claim.MarkReimbursed(now);

        Assert.Equal(ExpenseReimbursementStatus.Reimbursed, claim.ReimbursementStatus);
        Assert.Equal(now, claim.ReimbursedAt);
    }

    [Fact]
    public void MarkReimbursed_Twice_Throws()
    {
        var claim = CreateClaimWithTotal(500m);
        claim.SubmitForApproval();
        claim.AdvanceApproval();
        claim.AdvanceApproval();
        claim.MarkReimbursed(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => claim.MarkReimbursed(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cancel_WhilePending_Succeeds()
    {
        var claim = CreateClaimWithTotal(500m);
        claim.SubmitForApproval();

        claim.Cancel("duplicate submission");

        Assert.Equal(ExpenseClaimStatus.Cancelled, claim.Status);
        Assert.Null(claim.CurrentStage);
    }

    [Fact]
    public void RecalculateTotal_AfterApproval_Throws()
    {
        var claim = CreateClaimWithTotal(500m);
        claim.SubmitForApproval();
        claim.AdvanceApproval();
        claim.AdvanceApproval();

        Assert.Throws<InvalidOperationException>(() => claim.RecalculateTotal(600m));
    }

    private static ExpenseClaim CreateClaimWithTotal(decimal amount)
    {
        var claim = ExpenseClaim.Create(Guid.NewGuid(), "EXP-1", "USD", null);
        claim.RecalculateTotal(amount);
        return claim;
    }
}
