using GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerAdvance;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.Intercompany;
using GreenLand.Application.Features.Billing.Reports.Queries.GetArAgingReport;
using GreenLand.Application.Features.Billing.Reports.Queries.GetIncomeStatement;
using GreenLand.Application.Features.Billing.Reports.Queries.GetTrialBalance;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxSummary;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Intercompany;

/// <summary>Business documents belong to a group company (spec §47): what they post lands in that company's books.</summary>
public class CompanyOnDocumentsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _periodId;
    private readonly Guid _hospital;
    private readonly Guid _lab;
    private readonly Guid _customerId;
    private readonly Guid _receivable;
    private readonly Guid _revenue;
    private readonly Guid _cash;
    private readonly Guid _advances;

    private static readonly DateOnly Date = new(2026, 1, 15);

    public CompanyOnDocumentsTests()
    {
        var usd = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var hospital = Company.Create("HOSP", "GreenLand Hospital");
        var lab = Company.Create("LAB", "GreenLand Labs");
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Revenue", AccountType.Revenue, isPostingAccount: true);
        var cash = Account.Create("1010", "Bank", AccountType.Asset, isPostingAccount: true);
        var advances = Account.Create("2200", "Customer Advances", AccountType.Liability, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(usd);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Companies.AddRange(hospital, lab);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, cash, advances);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        (_periodId, _hospital, _lab, _customerId) = (period.Id, hospital.Id, lab.Id, customer.Id);
        (_receivable, _revenue, _cash, _advances) = (receivable.Id, revenue.Id, cash.Id, advances.Id);
    }

    public void Dispose() => _fixture.Dispose();

    private async Task<Guid> PostInvoiceAsync(decimal amount, Guid? companyId, Guid? branchId = null, Guid? taxCodeId = null, Guid? taxAccountId = null)
    {
        var created = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesInvoiceCommand(
                _customerId, _periodId, Date, _receivable, _revenue, taxAccountId, null,
                [new SalesInvoiceLineInput(null, "Consultation", 1m, amount, null, 0m, null, taxCodeId, null)], CompanyId: companyId, BranchId: branchId),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), new FakeCurrentUserService())
            .Handle(new PostSalesInvoiceCommand(created.Value), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return created.Value;
    }

    private Task<List<JournalEntryLine>> LinesAsync(Guid entryId) =>
        _fixture.DbContext.JournalEntryLines.AsNoTracking().Where(l => l.JournalEntryId == entryId).ToListAsync();

    [Fact]
    public async Task AnInvoiceAndItsCreditNote_PostToTheInvoicesCompany()
    {
        var invoiceId = await PostInvoiceAsync(500m, _lab);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId);
        Assert.Equal(_lab, invoice.CompanyId);
        Assert.All(await LinesAsync(invoice.JournalEntryId!.Value), l => Assert.Equal(_lab, l.CompanyId));

        var note = await new IssueCustomerCreditNoteCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new IssueCustomerCreditNoteCommand(invoiceId, 100m, _periodId, Date, null), CancellationToken.None);
        Assert.True(note.IsSuccess);
        var noteEntry = (await _fixture.DbContext.CustomerCreditNotes.AsNoTracking().SingleAsync()).JournalEntryId;
        Assert.All(await LinesAsync(noteEntry), l => Assert.Equal(_lab, l.CompanyId));
    }

    [Fact]
    public async Task APayment_TakesItsInvoicesCompany_AndCannotSpanTwoCompanies()
    {
        var labInvoice = await PostInvoiceAsync(300m, _lab);
        var hospitalInvoice = await PostInvoiceAsync(200m, _hospital);
        var handler = new RecordCustomerPaymentCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

        var mixed = await handler.Handle(new RecordCustomerPaymentCommand(
            _customerId, _periodId, Date, _cash, null,
            [new CustomerPaymentAllocationInput(labInvoice, 10m), new CustomerPaymentAllocationInput(hospitalInvoice, 10m)]), CancellationToken.None);
        Assert.Equal("CustomerPayment.MixedCompanies", mixed.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var paid = await handler.Handle(new RecordCustomerPaymentCommand(
            _customerId, _periodId, Date, _cash, null, [new CustomerPaymentAllocationInput(labInvoice, 300m)]), CancellationToken.None);
        Assert.True(paid.IsSuccess, paid.IsFailure ? paid.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var payment = await _fixture.DbContext.CustomerPayments.AsNoTracking().SingleAsync();
        Assert.Equal(_lab, payment.CompanyId);
        Assert.All(await LinesAsync(payment.JournalEntryId), l => Assert.Equal(_lab, l.CompanyId));
    }

    [Fact]
    public async Task AnAdvance_BelongsToItsCompany_AndOnlySettlesThatCompanysInvoices()
    {
        var hospitalInvoice = await PostInvoiceAsync(200m, _hospital);
        var labInvoice = await PostInvoiceAsync(200m, _lab);

        var advance = await new RecordCustomerAdvanceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordCustomerAdvanceCommand(_customerId, _periodId, Date, _cash, _advances, 150m, null, CompanyId: _lab), CancellationToken.None);
        Assert.True(advance.IsSuccess, advance.IsFailure ? advance.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var applyHandler = new ApplyCustomerCreditCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
        var wrongCompany = await applyHandler.Handle(new ApplyCustomerCreditCommand(advance.Value, hospitalInvoice, 50m, _periodId, Date, null), CancellationToken.None);
        Assert.Equal("CustomerCredit.CompanyMismatch", wrongCompany.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var applied = await applyHandler.Handle(new ApplyCustomerCreditCommand(advance.Value, labInvoice, 50m, _periodId, Date, null), CancellationToken.None);
        Assert.True(applied.IsSuccess, applied.IsFailure ? applied.FirstError.Message : null);
        Assert.All(await LinesAsync(applied.Value), l => Assert.Equal(_lab, l.CompanyId));
    }

    [Fact]
    public async Task AgingAndConsolidation_SeeEachDocumentInItsOwnCompany()
    {
        await PostInvoiceAsync(300m, _lab);
        await PostInvoiceAsync(200m, _hospital);
        await PostInvoiceAsync(50m, companyId: null);

        var labAging = (await new GetArAgingReportQueryHandler(_fixture.DbContext, new FakeDateTimeProvider())
            .Handle(new GetArAgingReportQuery(Date, _lab), CancellationToken.None)).Value;
        Assert.Equal(300m, labAging.Totals.Total);

        var worksheet = (await new GetConsolidationQueryHandler(_fixture.DbContext).Handle(new GetConsolidationQuery(_periodId), CancellationToken.None)).Value;
        var revenue = worksheet.Lines.Single(l => l.AccountId == _revenue);
        Assert.Equal(["HOSP", "LAB", "UNASSIGNED"], worksheet.Columns.Select(c => c.Code));
        Assert.Equal([-200m, -300m, -50m], revenue.Balances);
    }

    [Fact]
    public async Task ABranchOnTheInvoiceAndThePayment_IsOnEveryLineTheyPost()
    {
        var branch = Branch.Create("AMM", "Amman");
        _fixture.DbContext.Branches.Add(branch);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var invoiceId = await PostInvoiceAsync(100m, _hospital, branch.Id);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId);
        Assert.All(await LinesAsync(invoice.JournalEntryId!.Value), l => Assert.Equal(branch.Id, l.BranchId));

        var paid = await new RecordCustomerPaymentCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new RecordCustomerPaymentCommand(_customerId, _periodId, Date, _cash, null, [new CustomerPaymentAllocationInput(invoiceId, 100m)], BranchId: branch.Id),
            CancellationToken.None);
        Assert.True(paid.IsSuccess, paid.IsFailure ? paid.FirstError.Message : null);

        var payment = await _fixture.DbContext.CustomerPayments.AsNoTracking().SingleAsync(p => p.Id == paid.Value);
        Assert.Equal(branch.Id, payment.BranchId);
        Assert.All(await LinesAsync(payment.JournalEntryId), l => Assert.Equal(branch.Id, l.BranchId));
    }

    [Fact]
    public async Task AnUnknownBranch_IsRefused()
    {
        var created = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesInvoiceCommand(
                _customerId, _periodId, Date, _receivable, _revenue, null, null,
                [new SalesInvoiceLineInput(null, "Consultation", 1m, 10m, null, 0m, null, null, null)], BranchId: Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("SalesInvoice.InvalidBranch", created.FirstError.Code);
    }

    [Fact]
    public async Task Statements_CanBeDrawnForOneCompany()
    {
        await PostInvoiceAsync(300m, _lab);
        await PostInvoiceAsync(200m, _hospital);

        var labTrialBalance = (await new GetTrialBalanceQueryHandler(_fixture.DbContext).Handle(new GetTrialBalanceQuery(_periodId, _lab), CancellationToken.None)).Value;
        Assert.Equal(-300m, labTrialBalance.Lines.Single(l => l.AccountId == _revenue).Balance);
        Assert.Equal(labTrialBalance.TotalDebit, labTrialBalance.TotalCredit);

        var all = (await new GetTrialBalanceQueryHandler(_fixture.DbContext).Handle(new GetTrialBalanceQuery(_periodId), CancellationToken.None)).Value;
        Assert.Equal(-500m, all.Lines.Single(l => l.AccountId == _revenue).Balance);

        var hospitalIncome = await new GetIncomeStatementQueryHandler(_fixture.DbContext, new FakeCurrentUserService())
            .Handle(new GetIncomeStatementQuery(_periodId, _hospital), CancellationToken.None);
        Assert.Equal(200m, hospitalIncome.Value.TotalRevenue);
    }

    [Fact]
    public async Task TaxTransactions_BelongToTheInvoicesCompany_AndTheTaxSummaryCanBeDrawnPerCompany()
    {
        var vat = TaxCode.Create("VAT10", "VAT", 10m, new DateOnly(2026, 1, 1), null);
        var vatPayable = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        _fixture.DbContext.TaxCodes.Add(vat);
        _fixture.DbContext.Accounts.Add(vatPayable);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await PostInvoiceAsync(100m, _lab, taxCodeId: vat.Id, taxAccountId: vatPayable.Id);
        await PostInvoiceAsync(200m, _hospital, taxCodeId: vat.Id, taxAccountId: vatPayable.Id);

        var transactions = await _fixture.DbContext.TaxTransactions.AsNoTracking().ToListAsync();
        Assert.Equal(10m, transactions.Single(t => t.CompanyId == _lab).TaxAmount);

        var labTax = (await new GetTaxSummaryQueryHandler(_fixture.DbContext).Handle(new GetTaxSummaryQuery(_periodId, _lab), CancellationToken.None)).Value;
        Assert.Equal(10m, labTax.TotalOutputTax);
        var allTax = (await new GetTaxSummaryQueryHandler(_fixture.DbContext).Handle(new GetTaxSummaryQuery(_periodId), CancellationToken.None)).Value;
        Assert.Equal(30m, allTax.TotalOutputTax);
    }

    [Fact]
    public async Task AnInactiveCompany_IsRefusedOnADraft()
    {
        var lab = await _fixture.DbContext.Companies.SingleAsync(c => c.Id == _lab);
        lab.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var created = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesInvoiceCommand(
                _customerId, _periodId, Date, _receivable, _revenue, null, null,
                [new SalesInvoiceLineInput(null, "Consultation", 1m, 10m, null, 0m, null, null, null)], CompanyId: _lab),
            CancellationToken.None);

        Assert.Equal("SalesInvoice.InvalidCompany", created.FirstError.Code);
    }
}
