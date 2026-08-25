using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SupplierPayments;

public class RecordSupplierPaymentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _supplierId;
    private readonly Guid _invoiceAId;
    private readonly Guid _invoiceBId;
    private readonly Guid _cashAccountId;
    private readonly Guid _payableAccountId;
    private readonly Guid _fiscalPeriodId;

    public RecordSupplierPaymentCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        var invoiceA = PurchaseInvoice.Create(
            id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 300m);
        invoiceA.MarkPosted(Guid.NewGuid());

        var invoiceB = PurchaseInvoice.Create(
            id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 16), payable.Id, expense.Id, 200m);
        invoiceB.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(payable, expense, cash);
        _fixture.DbContext.PurchaseInvoices.AddRange(invoiceA, invoiceB);
        _fixture.DbContext.SaveChanges();

        _supplierId = supplier.Id;
        _invoiceAId = invoiceA.Id;
        _invoiceBId = invoiceB.Id;
        _cashAccountId = cash.Id;
        _payableAccountId = payable.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordSupplierPaymentCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_SingleAllocation_RecordsPaymentAndMarksInvoicePaid()
    {
        var command = new RecordSupplierPaymentCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, "Full settlement",
            [new SupplierPaymentAllocationInput(_invoiceAId, 300m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceAId);
        Assert.Equal(PurchaseInvoiceStatus.Paid, invoice.Status);

        var payment = await _fixture.DbContext.SupplierPayments.Include(p => p.Allocations).FirstAsync(p => p.Id == result.Value);
        Assert.Equal(300m, payment.Amount);
        Assert.Single(payment.Allocations);

        var journalEntry = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == payment.JournalEntryId);

        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("SupplierPayment", journalEntry.SourceType);
        Assert.Equal(_invoiceAId, journalEntry.SourceId);
    }

    [Fact]
    public async Task Handle_MultipleAllocations_SettlesBothInvoicesWithOneBalancedJournalEntry()
    {
        var command = new RecordSupplierPaymentCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, "Batch settlement",
            [new SupplierPaymentAllocationInput(_invoiceAId, 300m), new SupplierPaymentAllocationInput(_invoiceBId, 200m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoiceA = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceAId);
        var invoiceB = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceBId);
        Assert.Equal(PurchaseInvoiceStatus.Paid, invoiceA.Status);
        Assert.Equal(PurchaseInvoiceStatus.Paid, invoiceB.Status);

        var payment = await _fixture.DbContext.SupplierPayments.Include(p => p.Allocations).FirstAsync(p => p.Id == result.Value);
        Assert.Equal(500m, payment.Amount);
        Assert.Equal(2, payment.Allocations.Count);

        var journalEntry = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == payment.JournalEntryId);

        Assert.Null(journalEntry.SourceId);

        var cashLine = journalEntry.Lines.Single(l => l.AccountId == _cashAccountId);
        Assert.Equal(500m, cashLine.CreditAmount);

        var payableLines = journalEntry.Lines.Where(l => l.AccountId == _payableAccountId).ToList();
        Assert.Equal(500m, payableLines.Sum(l => l.DebitAmount));
    }

    [Fact]
    public async Task Handle_AllocationExceedingBalance_Fails()
    {
        var result = await CreateHandler().Handle(new RecordSupplierPaymentCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, null,
            [new SupplierPaymentAllocationInput(_invoiceAId, 400m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.ExceedsBalance", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AlreadyPaidInvoice_Fails()
    {
        await CreateHandler().Handle(new RecordSupplierPaymentCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, null,
            [new SupplierPaymentAllocationInput(_invoiceAId, 300m)]), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new RecordSupplierPaymentCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 21), _cashAccountId, null,
            [new SupplierPaymentAllocationInput(_invoiceAId, 1m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.InvoiceNotPosted", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new RecordSupplierPaymentCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, null,
            [new SupplierPaymentAllocationInput(_invoiceAId, 300m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
