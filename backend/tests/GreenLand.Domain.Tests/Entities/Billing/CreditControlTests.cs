using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class CreditControlTests
{
    private static readonly DateTimeOffset At = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private static CreditLimitApproval Pending(decimal amount = 200m) =>
        CreditLimitApproval.Request(CreditDocumentType.SalesOrder, Guid.NewGuid(), "SO-1", Guid.NewGuid(), amount, 900m, 1000m, Guid.NewGuid(), At);

    [Fact]
    public void Request_RaisesTheWorkflowSeamWithTheExcess()
    {
        var approval = Pending();

        var raised = Assert.IsType<CreditLimitApprovalRequestedDomainEvent>(Assert.Single(approval.DomainEvents));
        Assert.Equal(100m, raised.ExcessAmount);
        Assert.Equal(CreditLimitApprovalStatus.Pending, approval.Status);
    }

    [Fact]
    public void Covers_OnlyOnceDecidedAndOnlyUpToTheGrantedAmount()
    {
        var approval = Pending(200m);
        Assert.False(approval.Covers(200m));

        approval.Approve(At);

        Assert.True(approval.Covers(200m));
        Assert.False(approval.Covers(200.01m));
    }

    [Fact]
    public void Decide_Twice_Throws()
    {
        var approval = Pending();
        approval.Reject(At, "Customer on stop");

        Assert.Throws<InvalidOperationException>(() => approval.Approve(At));
        Assert.False(approval.Covers(1m));
    }

    [Fact]
    public void Override_IsDecidedImmediately()
    {
        var approval = CreditLimitApproval.Override(CreditDocumentType.SalesInvoice, Guid.NewGuid(), "INV-1", Guid.NewGuid(), 50m, 990m, 1000m, null, At);

        Assert.Equal(CreditLimitApprovalStatus.Overridden, approval.Status);
        Assert.Empty(approval.DomainEvents);
        Assert.True(approval.Covers(50m));
    }

    [Fact]
    public void Customer_SetCreditTerms_RejectsNegativeLimit()
    {
        var customer = Customer.Create("C1", "Acme", null, 100m, 30);

        customer.SetCreditTerms(500m, CreditLimitAction.RequireApproval);

        Assert.Equal(500m, customer.CreditLimit);
        Assert.Equal(CreditLimitAction.RequireApproval, customer.CreditAction);
        Assert.Throws<ArgumentOutOfRangeException>(() => customer.SetCreditTerms(-1m, null));
    }
}
