using GreenLand.Application.Features.Billing.PostingRules.Commands.CreatePostingRule;
using GreenLand.Application.Features.Billing.PostingRules.Commands.SetPostingRuleActive;
using GreenLand.Application.Features.Billing.PostingRules.Commands.UpdatePostingRule;
using GreenLand.Application.Features.Billing.PostingRules.Queries.ListPostingRuleEvents;
using GreenLand.Application.Features.Billing.PostingRules.Queries.ListPostingRules;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PostingRules;

/// <summary>Spec §83's Accounting Rules Engine: a business event's GL account mapping is admin-managed
/// data, not something baked into a command handler.</summary>
public class PostingRuleLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;
    private readonly Guid _taxId;

    public PostingRuleLifecycleTests()
    {
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var tax = Account.Create("2200", "VAT Payable", AccountType.Liability, isPostingAccount: true);

        _fixture.DbContext.Accounts.AddRange(receivable, revenue, tax);
        _fixture.DbContext.SaveChanges();

        _receivableId = receivable.Id;
        _revenueId = revenue.Id;
        _taxId = tax.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreatePostingRuleCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private UpdatePostingRuleCommandHandler UpdateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private SetPostingRuleActiveCommandHandler ActiveHandler() => new(_fixture.UnitOfWork);
    private ListPostingRulesQueryHandler ListHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Create_ValidRule_IsCreatedAndListedWithResolvedAccountCodes()
    {
        var result = await CreateHandler().Handle(
            new CreatePostingRuleCommand(PostingRuleEvents.SalesInvoicePosted, _receivableId, _revenueId, _taxId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var rules = (await ListHandler().Handle(new ListPostingRulesQuery(), CancellationToken.None)).Value;
        var rule = Assert.Single(rules);
        Assert.Equal(PostingRuleEvents.SalesInvoicePosted, rule.Event);
        Assert.Equal("1200", rule.DebitAccountCode);
        Assert.Equal("4000", rule.CreditAccountCode);
        Assert.Equal("2200", rule.TaxAccountCode);
        Assert.True(rule.IsActive);
    }

    [Fact]
    public async Task Create_UnrecognizedEvent_FailsValidation()
    {
        var command = new CreatePostingRuleCommand("NotARealEvent", _receivableId, null, null);
        var validator = new CreatePostingRuleCommandValidator();

        var validation = await validator.ValidateAsync(command);

        Assert.False(validation.IsValid);
    }

    [Fact]
    public async Task Create_SecondRuleForSameEvent_ReturnsConflict()
    {
        await CreateHandler().Handle(new CreatePostingRuleCommand(PostingRuleEvents.SalesInvoicePosted, _receivableId, _revenueId, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await CreateHandler().Handle(new CreatePostingRuleCommand(PostingRuleEvents.SalesInvoicePosted, _receivableId, null, null), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("PostingRule.EventAlreadyConfigured", second.FirstError.Code);
    }

    [Fact]
    public async Task Create_InactiveAccount_FailsValidation()
    {
        var inactive = Account.Create("1250", "Retired Receivable", AccountType.Asset, isPostingAccount: true);
        inactive.Deactivate();
        _fixture.DbContext.Accounts.Add(inactive);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreatePostingRuleCommand(PostingRuleEvents.SalesInvoicePosted, inactive.Id, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PostingRule.InvalidAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Update_ChangesTheMapping_InPlace_SameRuleId()
    {
        var createResult = await CreateHandler().Handle(new CreatePostingRuleCommand(PostingRuleEvents.SalesInvoicePosted, _receivableId, _revenueId, null), CancellationToken.None);
        var ruleId = createResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var newRevenue = Account.Create("4100", "Service Revenue", AccountType.Revenue, isPostingAccount: true);
        _fixture.DbContext.Accounts.Add(newRevenue);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var update = await UpdateHandler().Handle(new UpdatePostingRuleCommand(ruleId, _receivableId, newRevenue.Id, null), CancellationToken.None);
        Assert.True(update.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var rules = (await ListHandler().Handle(new ListPostingRulesQuery(), CancellationToken.None)).Value;
        var rule = Assert.Single(rules);
        Assert.Equal(ruleId, rule.Id);
        Assert.Equal("4100", rule.CreditAccountCode);
    }

    [Fact]
    public async Task SetActive_Deactivating_TogglesIsActive()
    {
        var createResult = await CreateHandler().Handle(new CreatePostingRuleCommand(PostingRuleEvents.SalesInvoicePosted, _receivableId, _revenueId, null), CancellationToken.None);
        var ruleId = createResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ActiveHandler().Handle(new SetPostingRuleActiveCommand(ruleId, false), CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var rule = await _fixture.DbContext.PostingRules.AsNoTracking().FirstAsync(r => r.Id == ruleId);
        Assert.False(rule.IsActive);
    }

    [Fact]
    public async Task ListEventTypes_ReturnsTheFixedCatalog()
    {
        var result = await new ListPostingRuleEventsQueryHandler().Handle(new ListPostingRuleEventsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value, e => e.Event == PostingRuleEvents.SalesInvoicePosted);
        Assert.Contains(result.Value, e => e.Event == PostingRuleEvents.PurchaseInvoicePosted);
    }

    public void Dispose() => _fixture.Dispose();
}
