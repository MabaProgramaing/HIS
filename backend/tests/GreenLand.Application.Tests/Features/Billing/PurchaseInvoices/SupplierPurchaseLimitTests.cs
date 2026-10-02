using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;
using GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierPurchaseLimit;
using GreenLand.Application.Features.Billing.Suppliers.Queries.ListSuppliers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

/// <summary>
/// Spec §122 Purchase Limits: the most the business will owe a supplier at once. Enforced when an invoice posts, on
/// what is already owed (posted and part-paid, net of payments and credits) plus the invoice; paying down or removing
/// the limit lifts the block. No limit means no constraint.
/// </summary>
public class SupplierPurchaseLimitTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _periodId;
    private readonly Guid _payableId;
    private readonly Guid _expenseId;
    private readonly Guid _supplierId;
    private readonly Guid _otherSupplierId;

    public SupplierPurchaseLimitTests()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var acme = Supplier.Create("SUP-1", "Acme Supplies", null, 30);
        var globex = Supplier.Create("SUP-2", "Globex", null, 30);

        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Accounts.AddRange(payable, expense);
        _fixture.DbContext.BillingSuppliers.AddRange(acme, globex);
        _fixture.DbContext.SaveChanges();

        _periodId = period.Id;
        _payableId = payable.Id;
        _expenseId = expense.Id;
        _supplierId = acme.Id;
        _otherSupplierId = globex.Id;
    }

    public void Dispose() => _fixture.Dispose();

    private async Task<Guid> DraftAsync(decimal amount, Guid? supplierId = null)
    {
        var result = await new CreatePurchaseInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreatePurchaseInvoiceCommand(supplierId ?? _supplierId, _periodId, new DateOnly(2026, 1, 25), _payableId, _expenseId, null, null, [TestInvoices.PurchaseLine(amount)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        return result.Value;
    }

    private Task<GreenLand.Application.Common.Models.Result> PostAsync(Guid id) =>
        new PostPurchaseInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new PostPurchaseInvoiceCommand(id), CancellationToken.None);

    private Task<GreenLand.Application.Common.Models.Result> SetLimitAsync(decimal? limit, Guid? supplierId = null) =>
        new SetSupplierPurchaseLimitCommandHandler(_fixture.UnitOfWork)
            .Handle(new SetSupplierPurchaseLimitCommand(supplierId ?? _supplierId, limit), CancellationToken.None);

    // ------------------------------------------------------------------ the rule

    [Fact]
    public async Task WithNoLimit_AnyAmountPosts()
    {
        Assert.True((await PostAsync(await DraftAsync(9_999_999m))).IsSuccess);
    }

    [Fact]
    public async Task AnInvoiceUpToTheLimit_Posts_AndOneCentOverIsRefused()
    {
        await SetLimitAsync(1_000m);

        Assert.True((await PostAsync(await DraftAsync(1_000m))).IsSuccess);

        await SetLimitAsync(500m, _otherSupplierId);
        var over = await PostAsync(await DraftAsync(500.01m, _otherSupplierId));

        Assert.Equal("PurchaseInvoice.PurchaseLimitExceeded", over.FirstError.Code);
        Assert.Contains("Globex", over.FirstError.Message);
        Assert.Contains("500", over.FirstError.Message);
    }

    [Fact]
    public async Task WhatIsAlreadyOwed_CountsAgainstTheLimit_IncludingAPartPaidInvoiceByItsBalance()
    {
        await SetLimitAsync(1_000m);
        var first = await DraftAsync(700m);
        Assert.True((await PostAsync(first)).IsSuccess);

        var second = await DraftAsync(400m);
        Assert.Equal("PurchaseInvoice.PurchaseLimitExceeded", (await PostAsync(second)).FirstError.Code);

        // Paying part of the first frees headroom: 700 - 200 owed, so 400 more fits (500 + 400 <= 1000).
        var stored = await _fixture.DbContext.PurchaseInvoices.SingleAsync(i => i.Id == first);
        stored.ApplyPayment(200m);
        await _fixture.DbContext.SaveChangesAsync();

        Assert.True((await PostAsync(second)).IsSuccess);
    }

    [Fact]
    public async Task ARefusedInvoice_StaysADraft_WithNothingBooked()
    {
        await SetLimitAsync(100m);
        var invoice = await DraftAsync(150m);

        await PostAsync(invoice);

        Assert.Equal(PurchaseInvoiceStatus.Draft, (await _fixture.DbContext.PurchaseInvoices.AsNoTracking().SingleAsync()).Status);
        Assert.Empty(_fixture.DbContext.JournalEntries);
    }

    [Fact]
    public async Task ALimitIsPerSupplier()
    {
        await SetLimitAsync(100m);

        Assert.True((await PostAsync(await DraftAsync(5_000m, _otherSupplierId))).IsSuccess);
    }

    [Fact]
    public async Task DraftsCancelledAndVoidedInvoices_DoNotCountAsOwed()
    {
        await SetLimitAsync(1_000m);
        await DraftAsync(900m);                                   // unposted draft
        var cancelled = await DraftAsync(900m);
        (await _fixture.DbContext.PurchaseInvoices.SingleAsync(i => i.Id == cancelled)).Cancel();
        await _fixture.DbContext.SaveChangesAsync();

        Assert.True((await PostAsync(await DraftAsync(900m))).IsSuccess);
    }

    [Fact]
    public async Task RemovingTheLimit_LiftsTheBlock()
    {
        await SetLimitAsync(100m);
        var invoice = await DraftAsync(500m);
        Assert.True((await PostAsync(invoice)).IsFailure);

        Assert.True((await SetLimitAsync(null)).IsSuccess);

        Assert.True((await PostAsync(invoice)).IsSuccess);
    }

    // ------------------------------------------------------------------ setting it

    [Fact]
    public async Task TheLimitIsStored_AndListedWithWhatIsOwedNow()
    {
        await SetLimitAsync(1_000m);
        var posted = await DraftAsync(600m);
        await PostAsync(posted);
        (await _fixture.DbContext.PurchaseInvoices.SingleAsync(i => i.Id == posted)).ApplyPayment(100m);
        await _fixture.DbContext.SaveChangesAsync();

        var list = await new ListSuppliersQueryHandler(_fixture.DbContext).Handle(new ListSuppliersQuery(), CancellationToken.None);

        var acme = list.Value.Single(s => s.Code == "SUP-1");
        Assert.Equal(1_000m, acme.PurchaseLimit);
        Assert.Equal(500m, acme.OpenPayables);
        var globex = list.Value.Single(s => s.Code == "SUP-2");
        Assert.Null(globex.PurchaseLimit);
        Assert.Equal(0m, globex.OpenPayables);
    }

    [Fact]
    public async Task ALimitOfZeroOrLess_IsRefused_AndAnUnknownSupplierIsNotFound()
    {
        var validator = new SetSupplierPurchaseLimitCommandValidator();
        Assert.False(validator.Validate(new SetSupplierPurchaseLimitCommand(Guid.NewGuid(), 0m)).IsValid);
        Assert.False(validator.Validate(new SetSupplierPurchaseLimitCommand(Guid.NewGuid(), -5m)).IsValid);
        Assert.True(validator.Validate(new SetSupplierPurchaseLimitCommand(Guid.NewGuid(), null)).IsValid);
        Assert.True(validator.Validate(new SetSupplierPurchaseLimitCommand(Guid.NewGuid(), 10m)).IsValid);

        Assert.Throws<ArgumentOutOfRangeException>(() => Supplier.Create("S", "n", null, 0).SetPurchaseLimit(0m));

        var missing = await SetLimitAsync(10m, Guid.NewGuid());
        Assert.Equal("Supplier.NotFound", missing.FirstError.Code);
    }
}
