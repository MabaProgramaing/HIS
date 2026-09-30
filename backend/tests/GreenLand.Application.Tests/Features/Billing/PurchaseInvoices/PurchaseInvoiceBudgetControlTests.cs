using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

/// <summary>
/// Spec §54 Budget Control only ever saw entries someone posted by hand. A purchase invoice builds and posts its own
/// entry, so a budgeted expense account could be pushed past its budget by invoices without anything objecting. These
/// prove the invoice post now meets the same rule: spend already posted counts, an over-budget invoice is refused
/// whole (still a Draft, nothing booked), and accounts nobody budgeted are left alone.
/// </summary>
public class PurchaseInvoiceBudgetControlTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _yearId;
    private readonly Guid _periodId;
    private readonly Guid _payableId;
    private readonly Guid _officeExpenseId;
    private readonly Guid _travelExpenseId;
    private readonly Guid _supplierId;

    public PurchaseInvoiceBudgetControlTests()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var office = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var travel = Account.Create("6010", "Travel Expense", AccountType.Expense, isPostingAccount: true);
        var supplier = Supplier.Create("SUP-1", "Acme Supplies", null, 30);

        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Accounts.AddRange(payable, office, travel);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        _yearId = year.Id;
        _periodId = period.Id;
        _payableId = payable.Id;
        _officeExpenseId = office.Id;
        _travelExpenseId = travel.Id;
        _supplierId = supplier.Id;
    }

    public void Dispose() => _fixture.Dispose();

    private void Budget(Guid accountId, decimal amount)
    {
        var budget = GreenLand.Domain.Entities.Billing.Budget.Create($"B-{Guid.NewGuid():N}"[..12], "Budget", _yearId);
        budget.AddLine(accountId, null, _periodId, amount);
        _fixture.DbContext.Budgets.Add(budget);
        _fixture.DbContext.SaveChanges();
    }

    private async Task<Guid> DraftAsync(Guid expenseAccountId, decimal amount)
    {
        var result = await new CreatePurchaseInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreatePurchaseInvoiceCommand(_supplierId, _periodId, new DateOnly(2026, 1, 25), _payableId, expenseAccountId, null, null, [TestInvoices.PurchaseLine(amount)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        return result.Value;
    }

    private Task<GreenLand.Application.Common.Models.Result> PostAsync(Guid invoiceId) =>
        new PostPurchaseInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

    private async Task<PurchaseInvoiceStatus> StatusAsync(Guid id) =>
        (await _fixture.DbContext.PurchaseInvoices.AsNoTracking().SingleAsync(i => i.Id == id)).Status;

    [Fact]
    public async Task AnExpenseAccountNobodyBudgeted_PostsFreely()
    {
        Budget(_travelExpenseId, 10m);
        var invoice = await DraftAsync(_officeExpenseId, 1_000_000m);

        Assert.True((await PostAsync(invoice)).IsSuccess);
    }

    [Fact]
    public async Task AnInvoiceWithinBudget_Posts_IncludingOneThatUsesTheWholeBudget()
    {
        Budget(_officeExpenseId, 100m);
        var invoice = await DraftAsync(_officeExpenseId, 100m);

        Assert.True((await PostAsync(invoice)).IsSuccess);
        Assert.Equal(PurchaseInvoiceStatus.Posted, await StatusAsync(invoice));
    }

    [Fact]
    public async Task AnInvoiceThatWouldExceedTheBudget_IsRefusedWhole_StillADraftWithNothingBooked()
    {
        Budget(_officeExpenseId, 100m);
        var invoice = await DraftAsync(_officeExpenseId, 100.01m);

        var result = await PostAsync(invoice);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.BudgetExceeded", result.FirstError.Code);
        Assert.Contains("5000", result.FirstError.Message);
        Assert.Equal(PurchaseInvoiceStatus.Draft, await StatusAsync(invoice));
        Assert.Empty(_fixture.DbContext.JournalEntries);
    }

    /// <summary>The budget is for the year to date, so what earlier invoices already posted counts against it.</summary>
    [Fact]
    public async Task SpendAlreadyPosted_CountsAgainstTheBudget()
    {
        Budget(_officeExpenseId, 100m);
        var first = await DraftAsync(_officeExpenseId, 60m);
        var second = await DraftAsync(_officeExpenseId, 60m);
        var third = await DraftAsync(_officeExpenseId, 40m);

        Assert.True((await PostAsync(first)).IsSuccess);

        var refused = await PostAsync(second);
        Assert.Equal("JournalEntry.BudgetExceeded", refused.FirstError.Code);
        Assert.Equal(PurchaseInvoiceStatus.Draft, await StatusAsync(second));

        Assert.True((await PostAsync(third)).IsSuccess);
    }

    [Fact]
    public async Task ABudgetOnOneAccount_DoesNotBlockAnotherAccount()
    {
        Budget(_officeExpenseId, 10m);
        Budget(_travelExpenseId, 500m);
        var travel = await DraftAsync(_travelExpenseId, 400m);

        Assert.True((await PostAsync(travel)).IsSuccess);
    }
}
