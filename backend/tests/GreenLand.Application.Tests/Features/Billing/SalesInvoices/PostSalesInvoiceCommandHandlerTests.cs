using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.VoidSalesInvoice;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

public class PostSalesInvoiceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _invoiceId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _revenueAccountId;
    private readonly Guid _fiscalPeriodId;

    public PostSalesInvoiceCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        var invoice = TestInvoices.Sales(
            id => $"INV-{id:N}"[..8], customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m, "Consulting");

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();

        _invoiceId = invoice.Id;
        _receivableAccountId = receivable.Id;
        _revenueAccountId = revenue.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private PostSalesInvoiceCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), new FakeCurrentUserService());

    [Fact]
    public async Task Handle_DraftInvoice_PostsAndCreatesBalancedJournalEntry()
    {
        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(_invoiceId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(SalesInvoiceStatus.Posted, invoice.Status);
        Assert.NotNull(invoice.JournalEntryId);

        var journalEntry = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == invoice.JournalEntryId);

        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("SalesInvoice", journalEntry.SourceType);
        Assert.Equal(_invoiceId, journalEntry.SourceId);
        Assert.Equal(2, journalEntry.Lines.Count);

        var receivableLine = journalEntry.Lines.Single(l => l.AccountId == _receivableAccountId);
        var revenueLine = journalEntry.Lines.Single(l => l.AccountId == _revenueAccountId);

        Assert.Equal(500m, receivableLine.DebitAmount);
        Assert.Equal(0m, receivableLine.CreditAmount);
        Assert.Equal(0m, revenueLine.DebitAmount);
        Assert.Equal(500m, revenueLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_AlreadyPostedInvoice_Fails()
    {
        await CreateHandler().Handle(new PostSalesInvoiceCommand(_invoiceId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(_invoiceId), CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(_invoiceId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ExceedsCustomerCreditLimit_Fails()
    {
        var customer = Customer.Create("CUST2", "Small Credit Co", null, 300m, 30);
        var invoice = TestInvoices.Sales(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, 500m);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(invoice.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.CreditLimitExceeded", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CreditLimitZero_TreatedAsUnlimited()
    {
        var customer = Customer.Create("CUST3", "No Limit Co", null, 0m, 30);
        var invoice = TestInvoices.Sales(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, 1_000_000m);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(invoice.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_CombinedWithExistingOutstandingInvoice_ExceedsLimit()
    {
        var customer = Customer.Create("CUST4", "Partial Room Co", null, 600m, 30);
        var firstInvoice = TestInvoices.Sales(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 10), _receivableAccountId, _revenueAccountId, 400m);
        var secondInvoice = TestInvoices.Sales(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, 300m);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.SalesInvoices.AddRange(firstInvoice, secondInvoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var firstResult = await CreateHandler().Handle(new PostSalesInvoiceCommand(firstInvoice.Id), CancellationToken.None);
        Assert.True(firstResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // The second invoice alone (300) is under the limit (600), but combined with the first
        // invoice's still-outstanding 400 it would bring the customer to 700 -- over the limit.
        var secondResult = await CreateHandler().Handle(new PostSalesInvoiceCommand(secondInvoice.Id), CancellationToken.None);

        Assert.True(secondResult.IsFailure);
        Assert.Equal("SalesInvoice.CreditLimitExceeded", secondResult.FirstError.Code);
    }

    private sealed record TaxedInvoiceSetup(Guid InvoiceId, Guid LabRevenueId, Guid TaxPayableId, Guid TaxCodeId);

    /// <summary>Three lines over two revenue accounts: 2 x 150 consultation at 15%, 4 x 25 dressings
    /// less 10% untaxed, and 1 x 80 lab test at 15% -- net 300 + 90 + 80 = 470, tax 45 + 12 = 57.</summary>
    private async Task<TaxedInvoiceSetup> SeedTaxedInvoiceAsync()
    {
        var labRevenue = Account.Create("4100", "Lab Revenue", AccountType.Revenue, isPostingAccount: true);
        var taxPayable = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var vat = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);
        var customer = await _fixture.DbContext.Customers.FirstAsync();

        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 20), _receivableAccountId, _revenueAccountId, taxPayable.Id);
        invoice.SetLines(
        [
            new InvoiceLineDraft(null, "Consultation", 2m, 150m) { Tax = InvoiceLineTax.ForCode(vat.Id, 15m) },
            new InvoiceLineDraft(null, "Dressing", 4m, 25m) { DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 10m },
            new InvoiceLineDraft(null, "CBC panel", 1m, 80m) { AccountId = labRevenue.Id, Tax = InvoiceLineTax.ForCode(vat.Id, 15m) },
        ]);

        _fixture.DbContext.Accounts.AddRange(labRevenue, taxPayable);
        _fixture.DbContext.TaxCodes.Add(vat);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new TaxedInvoiceSetup(invoice.Id, labRevenue.Id, taxPayable.Id, vat.Id);
    }

    [Fact]
    public async Task Handle_MultiLineTaxedInvoice_PostsBalancedEntryGroupedByAccount()
    {
        var setup = await SeedTaxedInvoiceAsync();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(setup.InvoiceId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == setup.InvoiceId);
        Assert.Equal(527m, invoice.Amount);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == invoice.JournalEntryId);

        Assert.Equal(4, journalEntry.Lines.Count);
        Assert.Equal(journalEntry.Lines.Sum(l => l.DebitAmount), journalEntry.Lines.Sum(l => l.CreditAmount));
        Assert.Equal(527m, journalEntry.Lines.Single(l => l.AccountId == _receivableAccountId).DebitAmount);
        Assert.Equal(390m, journalEntry.Lines.Single(l => l.AccountId == _revenueAccountId).CreditAmount);
        Assert.Equal(80m, journalEntry.Lines.Single(l => l.AccountId == setup.LabRevenueId).CreditAmount);
        Assert.Equal(57m, journalEntry.Lines.Single(l => l.AccountId == setup.TaxPayableId).CreditAmount);
    }

    [Fact]
    public async Task Handle_MultiLineTaxedInvoice_RecordsATaxTransactionPerTaxedLine()
    {
        var setup = await SeedTaxedInvoiceAsync();

        await CreateHandler().Handle(new PostSalesInvoiceCommand(setup.InvoiceId), CancellationToken.None);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == setup.InvoiceId);
        var transactions = await _fixture.DbContext.TaxTransactions.OrderBy(t => t.TaxableAmount).ToListAsync();

        Assert.Equal(2, transactions.Count);
        Assert.All(transactions, t =>
        {
            Assert.Equal(TaxDirection.Output, t.Direction);
            Assert.Equal(setup.TaxCodeId, t.TaxCodeId);
            Assert.Equal(setup.TaxPayableId, t.TaxAccountId);
            Assert.Equal(invoice.JournalEntryId, t.JournalEntryId);
        });
        Assert.Equal([80m, 300m], transactions.Select(t => t.TaxableAmount));
        Assert.Equal([12m, 45m], transactions.Select(t => t.TaxAmount));
    }

    [Fact]
    public async Task Handle_PostedThenVoided_TaxReconciliationStaysInBalance()
    {
        var setup = await SeedTaxedInvoiceAsync();
        await CreateHandler().Handle(new PostSalesInvoiceCommand(setup.InvoiceId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var reconciliation = new GetTaxReconciliationQueryHandler(_fixture.DbContext);

        var afterPost = await reconciliation.Handle(new GetTaxReconciliationQuery(), CancellationToken.None);
        var payable = Assert.Single(afterPost.Value.Lines);
        Assert.Equal(-57m, payable.SubledgerBalance);
        Assert.Equal(-57m, payable.GlBalance);

        var voided = await new VoidSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new VoidSalesInvoiceCommand(setup.InvoiceId, new DateOnly(2026, 1, 25)), CancellationToken.None);
        Assert.True(voided.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterVoid = await reconciliation.Handle(new GetTaxReconciliationQuery(), CancellationToken.None);
        Assert.Equal(0m, afterVoid.Value.TotalDifference);
        Assert.Equal(0m, afterVoid.Value.TotalSubledgerBalance);
    }

    [Fact]
    public async Task Handle_TaxGroupGainedAMemberSinceDrafting_FailsRatherThanPostingAStaleFigure()
    {
        var taxPayable = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var federal = TaxCode.Create("FED10", "Federal", 10m, new DateOnly(2026, 1, 1), null);
        var local = TaxCode.Create("LOC5", "Local", 5m, new DateOnly(2026, 1, 1), null);
        var group = TaxGroup.Create("FEDLOC", "Federal + Local");
        group.AddMember(federal.Id, isCompound: false);
        var customer = await _fixture.DbContext.Customers.FirstAsync();

        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 20), _receivableAccountId, _revenueAccountId, taxPayable.Id);
        invoice.SetLines(
            [new InvoiceLineDraft(null, "Consultation", 1m, 100m) { Tax = InvoiceLineTax.ForGroup(group.Id, [new TaxRateComponent(federal.Id, 10m, false)]) }]);

        group.AddMember(local.Id, isCompound: false);

        _fixture.DbContext.Accounts.Add(taxPayable);
        _fixture.DbContext.TaxCodes.AddRange(federal, local);
        _fixture.DbContext.TaxGroups.Add(group);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(invoice.Id), CancellationToken.None);

        // Re-pricing at posting (InvoicePricingResolver) catches the drift before the tax records would.
        Assert.True(result.IsFailure);
        Assert.Equal("InvoicePricing.ConfigurationChanged", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
