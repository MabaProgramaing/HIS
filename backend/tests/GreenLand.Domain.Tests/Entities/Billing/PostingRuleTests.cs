using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class PostingRuleTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var rule = PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, Guid.NewGuid(), Guid.NewGuid(), null);

        Assert.True(rule.IsActive);
    }

    [Fact]
    public void Create_UnrecognizedEvent_Throws() =>
        Assert.Throws<ArgumentException>(() => PostingRule.Create("SomethingMadeUp", Guid.NewGuid(), null, null));

    [Fact]
    public void Create_WithNoAccountsAtAll_Throws() =>
        Assert.Throws<ArgumentException>(() => PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, null, null, null));

    [Fact]
    public void Create_WithOnlyOneAccount_Succeeds()
    {
        var rule = PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, Guid.NewGuid(), null, null);

        Assert.NotNull(rule.DebitAccountId);
        Assert.Null(rule.CreditAccountId);
    }

    [Fact]
    public void SetAccounts_ChangesTheMapping_InPlace()
    {
        var original = Guid.NewGuid();
        var replacement = Guid.NewGuid();
        var rule = PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, original, null, null);

        rule.SetAccounts(replacement, null, null);

        Assert.Equal(replacement, rule.DebitAccountId);
    }

    [Fact]
    public void SetAccounts_WithNoAccountsAtAll_Throws()
    {
        var rule = PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, Guid.NewGuid(), null, null);

        Assert.Throws<ArgumentException>(() => rule.SetAccounts(null, null, null));
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var rule = PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, Guid.NewGuid(), null, null);

        rule.Deactivate();
        Assert.False(rule.IsActive);

        rule.Reactivate();
        Assert.True(rule.IsActive);
    }
}
