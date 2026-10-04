using GreenLand.Application.Features.Billing.SalesControls;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesControls;

/// <summary>Minimum price, discount ceilings, minimum margin, loss-making sales and restricted items (spec §124-125).</summary>
public class SalesControlTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid(), GrantedPermissions = [] };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero));
    private readonly Guid _customerId;
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _periodId;

    private static readonly DateOnly Day = new(2026, 3, 2);

    public SalesControlTests()
    {
        var db = _fixture.DbContext;
        var usd = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Clinics", null, 0m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(fiscalYear.Id, "March", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var category = ItemCategory.Create("CAT1", "Consumables");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("GLOVE", "Surgical gloves", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Main store");

        // 100 gloves on hand at 10.00 each: the cost the margin is measured against.
        var cost = ItemCostState.Create(item.Id, warehouse.Id, "USD");
        cost.ReceiveAt(100m, 10m);

        db.Currencies.Add(usd);
        db.Customers.Add(customer);
        db.FiscalYears.Add(fiscalYear);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(receivable, revenue);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, null));
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.Items.Add(item);
        db.Warehouses.Add(warehouse);
        db.ItemCostStates.Add(cost);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        (_customerId, _itemId, _warehouseId, _periodId) = (customer.Id, item.Id, warehouse.Id, period.Id);
    }

    public void Dispose() => _fixture.Dispose();

    private async Task SetPolicyAsync(decimal? margin = null, decimal? maxDiscount = null, decimal? manual = null, bool loss = false, SalesControlAction action = SalesControlAction.RequireApproval)
    {
        var result = await new SetSalesControlPolicyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetSalesControlPolicyCommand(margin, maxDiscount, manual, loss, action), CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task SetItemAsync(decimal? minimumPrice, bool restricted = false)
    {
        var result = await new SetItemSalesControlCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetItemSalesControlCommand(_itemId, minimumPrice, restricted), CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>10 gloves at <paramref name="price"/>, optionally with a manual percentage discount.</summary>
    private async Task<Guid> DraftAsync(decimal price, decimal discountPercent = 0m)
    {
        var created = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesInvoiceCommand(_customerId, _periodId, Day, null, null, null, null,
                [new SalesInvoiceLineInput(_itemId, null, 10m, price, discountPercent > 0 ? InvoiceDiscountType.Percentage : null, discountPercent, null, null, null)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return created.Value;
    }

    private async Task<GreenLand.Application.Common.Models.Result> PostAsync(Guid invoiceId, bool overrideControls = false)
    {
        var result = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock, _user)
            .Handle(new PostSalesInvoiceCommand(invoiceId, OverrideSalesControls: overrideControls), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    private async Task<SalesControlCheckDto> CheckAsync(Guid invoiceId) =>
        (await new CheckSalesControlsQueryHandler(_fixture.DbContext, _user, _clock)
            .Handle(new CheckSalesControlsQuery(SalesControlDocumentType.SalesInvoice, invoiceId), CancellationToken.None)).Value;

    [Fact]
    public async Task WithNoControlsConfigured_EverySaleGoesThrough()
    {
        var invoiceId = await DraftAsync(price: 5m);

        Assert.True((await PostAsync(invoiceId)).IsSuccess);
    }

    [Fact]
    public async Task SellingBelowAnItemsMinimumPrice_NeedsApproval()
    {
        await SetItemAsync(minimumPrice: 15m);
        var invoiceId = await DraftAsync(price: 12m);

        var check = await CheckAsync(invoiceId);
        var breach = Assert.Single(check.Breaches);
        Assert.Equal("MIN_PRICE", breach.Code);
        Assert.Equal(SalesControlVerdict.ApprovalRequired, check.Verdict);

        var posted = await PostAsync(invoiceId);
        Assert.Equal("SalesInvoice.SalesControlApprovalRequired", posted.FirstError.Code);
    }

    [Fact]
    public async Task AGrossMarginBelowTheFloor_IsCaught_AndOnlyWarnsWhenThePolicySaysSo()
    {
        await SetPolicyAsync(margin: 20m, action: SalesControlAction.Warn);
        var invoiceId = await DraftAsync(price: 11m);   // 110 sales on 100 cost: 9.09%

        var check = await CheckAsync(invoiceId);
        Assert.Equal(9.09m, check.MarginPercent);
        Assert.Equal("MIN_MARGIN", Assert.Single(check.Breaches).Code);
        Assert.Equal(SalesControlVerdict.Warn, check.Verdict);
        Assert.True((await PostAsync(invoiceId)).IsSuccess);
    }

    [Fact]
    public async Task ALossMakingSale_IsBlocked_UnlessTheOverridePermissionIsUsed()
    {
        await SetPolicyAsync(margin: 5m, loss: true, action: SalesControlAction.Block);
        var invoiceId = await DraftAsync(price: 9m);    // 90 sales on 100 cost

        var check = await CheckAsync(invoiceId);
        Assert.Equal("LOSS", Assert.Single(check.Breaches).Code);

        Assert.Equal("SalesInvoice.SalesControlBreached", (await PostAsync(invoiceId)).FirstError.Code);
        Assert.Equal("SalesInvoice.SalesControlOverrideForbidden", (await PostAsync(invoiceId, overrideControls: true)).FirstError.Code);

        _user.GrantedPermissions = [SalesControlEngine.OverridePermission];
        Assert.True((await PostAsync(invoiceId, overrideControls: true)).IsSuccess);

        var approval = await _fixture.DbContext.SalesControlApprovals.AsNoTracking().SingleAsync();
        Assert.Equal(SalesControlApprovalStatus.Overridden, approval.Status);
        Assert.Contains("loss", approval.Breaches);
    }

    [Fact]
    public async Task AHandEnteredDiscountAboveTheThreshold_NeedsApproval_AndTheOverallCeilingAppliesToo()
    {
        await SetPolicyAsync(maxDiscount: 30m, manual: 10m);
        var invoiceId = await DraftAsync(price: 20m, discountPercent: 15m);

        var check = await CheckAsync(invoiceId);
        Assert.Equal("MANUAL_DISCOUNT", Assert.Single(check.Breaches).Code);

        var deep = await DraftAsync(price: 20m, discountPercent: 40m);
        Assert.Equal(["MANUAL_DISCOUNT", "MAX_DISCOUNT"], (await CheckAsync(deep)).Breaches.Select(b => b.Code).Order());
    }

    [Fact]
    public async Task AnApprovalCoversTheDocumentAsItWasApproved()
    {
        await SetItemAsync(minimumPrice: null, restricted: true);
        var invoiceId = await DraftAsync(price: 20m);

        var check = await CheckAsync(invoiceId);
        Assert.Equal("RESTRICTED", Assert.Single(check.Breaches).Code);

        // With no published workflow nobody could decide a request, so it is refused rather than left waiting.
        var request = await new RequestSalesControlApprovalCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _user, _clock)
            .Handle(new RequestSalesControlApprovalCommand(SalesControlDocumentType.SalesInvoice, invoiceId), CancellationToken.None);
        Assert.Equal("SalesControlApproval.NoWorkflow", request.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        // As the workflow would: an approval for exactly these breaches, then approved.
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId);
        var approval = SalesControlApproval.Request(SalesControlDocumentType.SalesInvoice, invoiceId, invoice.Number, _customerId, invoice.Amount,
            SalesControlEngine.Describe(check.Breaches), SalesControlEngine.Signature(check.Breaches), _user.UserId, _clock.UtcNow);
        _fixture.DbContext.SalesControlApprovals.Add(approval);
        await _fixture.DbContext.SaveChangesAsync();
        Assert.Equal(SalesControlVerdict.ApprovalPending, (await CheckAsync(invoiceId)).Verdict);

        approval.Approve(_clock.UtcNow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(SalesControlVerdict.Covered, (await CheckAsync(invoiceId)).Verdict);
        Assert.True((await PostAsync(invoiceId)).IsSuccess);
    }

    [Fact]
    public async Task ASalesOrderIsCheckedWhenItIsSubmitted()
    {
        await SetItemAsync(minimumPrice: 15m);

        var created = await new CreateSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesOrderCommand(_customerId, Day, _warehouseId, "Restock", [new SalesInvoiceLineInput(_itemId, null, 10m, 12m, null, 0m, null, null, null)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var submitted = await new SubmitSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _user, _clock)
            .Handle(new SubmitSalesOrderCommand(created.Value), CancellationToken.None);

        Assert.Equal("SalesOrder.SalesControlApprovalRequired", submitted.FirstError.Code);
    }
}
