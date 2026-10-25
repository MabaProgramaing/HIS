using GreenLand.Application.Features.Billing.Credit;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Credit;

/// <summary>The Credit Management Engine (spec §13): exposure, and Warn / Block / Require Approval / override
/// enforced on sales orders and invoice posting.</summary>
public class CreditManagementTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 3, 2);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid() };

    private readonly Guid _customerId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;

    public CreditManagementTests()
    {
        var db = _fixture.DbContext;

        var customer = Customer.Create("CUST1", "Acme Clinics", null, 1000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "Q1", new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        db.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        db.Customers.Add(customer);
        db.FiscalYears.Add(fiscalYear);
        db.FiscalPeriods.Add(fiscalPeriod);
        db.Accounts.AddRange(receivable, revenue);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, null));
        db.SaveChanges();

        _customerId = customer.Id;
        _fiscalPeriodId = fiscalPeriod.Id;
        _receivableId = receivable.Id;
        _revenueId = revenue.Id;

        db.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private CreditControl Engine() => new(_fixture.DbContext, _user, _clock);

    private async Task<SalesInvoice> PostedInvoiceAsync(decimal amount, DateOnly date)
    {
        var invoice = TestInvoices.Sales(id => $"INV-{id:N}", _customerId, _fiscalPeriodId, date, _receivableId, _revenueId, amount);
        invoice.MarkPosted(Guid.NewGuid());
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        return invoice;
    }

    private async Task<Guid> DraftOrderAsync(decimal amount)
    {
        var created = await new CreateSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesOrderCommand(_customerId, Day, null, null, [TestInvoices.SalesLine(amount)]), CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return created.Value;
    }

    private Task<GreenLand.Application.Common.Models.Result> SubmitAsync(Guid orderId, bool overrideLimit = false) =>
        new SubmitSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _user, _clock)
            .Handle(new SubmitSalesOrderCommand(orderId, overrideLimit), CancellationToken.None);

    private Task<GreenLand.Application.Common.Models.Result> ConfirmAsync(Guid orderId, bool overrideLimit = false) =>
        new ConfirmSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock)
            .Handle(new ConfirmSalesOrderCommand(orderId, overrideLimit), CancellationToken.None);

    private async Task SetActionAsync(CreditLimitAction? customerAction, CreditLimitAction? policy = null)
    {
        var customer = await _fixture.DbContext.Customers.FirstAsync(c => c.Id == _customerId);
        customer.SetCreditTerms(customer.CreditLimit, customerAction);

        if (policy is { } action)
            _fixture.DbContext.CreditControlPolicies.Add(CreditControlPolicy.Create(action));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Exposure_AddsOutstandingInvoicesAndUninvoicedConfirmedOrders()
    {
        await PostedInvoiceAsync(300m, new DateOnly(2026, 1, 5)); // due 4 Feb: overdue on 2 Mar
        await PostedInvoiceAsync(200m, new DateOnly(2026, 2, 20)); // due 22 Mar: current

        var orderId = await DraftOrderAsync(150m);
        Assert.True((await SubmitAsync(orderId)).IsSuccess);
        Assert.True((await ConfirmAsync(orderId)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var exposure = await Engine().ExposureAsync(_customerId, CancellationToken.None);

        Assert.NotNull(exposure);
        Assert.Equal(500m, exposure.OutstandingInvoices);
        Assert.Equal(300m, exposure.OverdueAmount);
        Assert.Equal(150m, exposure.OpenOrders);
        Assert.Equal(650m, exposure.Exposure);
        Assert.Equal(350m, exposure.AvailableCredit);
        Assert.Equal(CreditLimitAction.Block, exposure.EffectiveAction);
    }

    [Fact]
    public async Task Exposure_DraftOrdersAreNotCommitments()
    {
        await DraftOrderAsync(400m);

        var exposure = await Engine().ExposureAsync(_customerId, CancellationToken.None);

        Assert.Equal(0m, exposure!.OpenOrders);
    }

    [Fact]
    public async Task SalesOrderSubmit_OverLimitUnderDefaultBlock_IsRefused()
    {
        await PostedInvoiceAsync(900m, Day);
        var orderId = await DraftOrderAsync(200m);

        var result = await SubmitAsync(orderId);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesOrder.CreditLimitExceeded", result.FirstError.Code);
    }

    [Fact]
    public async Task SalesOrderConfirm_ChecksAgainstOrdersConfirmedSinceSubmission()
    {
        var first = await DraftOrderAsync(600m);
        var second = await DraftOrderAsync(600m);
        Assert.True((await SubmitAsync(first)).IsSuccess);
        Assert.True((await SubmitAsync(second)).IsSuccess);
        Assert.True((await ConfirmAsync(first)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ConfirmAsync(second);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesOrder.CreditLimitExceeded", result.FirstError.Code);
    }

    [Fact]
    public async Task Warn_LetsTheDocumentThrough_AndKeepsTheBreachOnFile()
    {
        await SetActionAsync(null, CreditLimitAction.Warn);
        await PostedInvoiceAsync(900m, Day);
        var orderId = await DraftOrderAsync(200m);

        Assert.True((await SubmitAsync(orderId)).IsSuccess);

        // The breach is kept on file, not just shown once in the preview: one Warned record per time it went through.
        var warned = Assert.Single(await _fixture.DbContext.CreditLimitApprovals.AsNoTracking().ToListAsync());
        Assert.Equal(CreditLimitApprovalStatus.Warned, warned.Status);
        Assert.Equal(orderId, warned.DocumentId);
        Assert.Equal(900m, warned.ExposureAtRequest);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await ConfirmAsync(orderId)).IsSuccess);
        Assert.Equal(2, await _fixture.DbContext.CreditLimitApprovals.CountAsync());
    }

    [Fact]
    public async Task CustomerAction_WinsOverThePolicy()
    {
        await SetActionAsync(CreditLimitAction.Block, CreditLimitAction.Warn);
        await PostedInvoiceAsync(900m, Day);
        var orderId = await DraftOrderAsync(200m);

        var result = await SubmitAsync(orderId);

        Assert.Equal("SalesOrder.CreditLimitExceeded", result.FirstError.Code);
    }

    [Fact]
    public async Task Override_WithPermission_PassesAndIsRecorded()
    {
        await PostedInvoiceAsync(900m, Day);
        var orderId = await DraftOrderAsync(200m);

        var result = await SubmitAsync(orderId, overrideLimit: true);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var record = await _fixture.DbContext.CreditLimitApprovals.AsNoTracking().SingleAsync();
        Assert.Equal(CreditLimitApprovalStatus.Overridden, record.Status);
        Assert.Equal(orderId, record.DocumentId);
        Assert.Equal(900m, record.ExposureAtRequest);

        // The override covers the order at this amount, so confirmation does not ask again.
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await ConfirmAsync(orderId)).IsSuccess);
    }

    [Fact]
    public async Task Override_WithoutPermission_IsForbidden()
    {
        _user.GrantedPermissions = [];
        await PostedInvoiceAsync(900m, Day);
        var orderId = await DraftOrderAsync(200m);

        var result = await SubmitAsync(orderId, overrideLimit: true);

        Assert.Equal("SalesOrder.CreditOverrideForbidden", result.FirstError.Code);
    }

    [Fact]
    public async Task RequireApproval_RefusesUntilAnApprovalCoversTheDocument()
    {
        await SetActionAsync(CreditLimitAction.RequireApproval);
        await PostedInvoiceAsync(900m, Day);
        var orderId = await DraftOrderAsync(200m);

        var refused = await SubmitAsync(orderId);
        Assert.Equal("SalesOrder.CreditApprovalRequired", refused.FirstError.Code);

        // No published workflow: nobody could decide the request, so it is not accepted.
        var request = await new RequestCreditApprovalCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _user, _clock)
            .Handle(new RequestCreditApprovalCommand(CreditDocumentType.SalesOrder, orderId), CancellationToken.None);
        Assert.Equal("CreditLimitApproval.NoWorkflow", request.FirstError.Code);

        var pending = CreditLimitApproval.Request(CreditDocumentType.SalesOrder, orderId, "SO-1", _customerId, 200m, 900m, 1000m, _user.UserId, _clock.UtcNow);
        _fixture.DbContext.CreditLimitApprovals.Add(pending);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal("SalesOrder.CreditApprovalPending", (await SubmitAsync(orderId)).FirstError.Code);

        var approval = await _fixture.DbContext.CreditLimitApprovals.FirstAsync();
        approval.Approve(_clock.UtcNow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await SubmitAsync(orderId)).IsSuccess);
    }

    [Fact]
    public async Task InvoicePosting_CountsOpenOrdersTowardsTheLimit()
    {
        var orderId = await DraftOrderAsync(800m);
        Assert.True((await SubmitAsync(orderId)).IsSuccess);
        Assert.True((await ConfirmAsync(orderId)).IsSuccess);

        var created = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateSalesInvoiceCommand(_customerId, _fiscalPeriodId, Day, null, null, null, null, [TestInvoices.SalesLine(300m)]), CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock, _user)
            .Handle(new PostSalesInvoiceCommand(created.Value), CancellationToken.None);

        Assert.Equal("SalesInvoice.CreditLimitExceeded", result.FirstError.Code);
    }
}
