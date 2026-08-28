using GreenLand.Application.Features.Billing.SupplierPayments.Queries.ListSupplierPayments;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.SupplierPayments;

public class ListSupplierPaymentsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private ListSupplierPaymentsQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_ReturnsPaymentWithAllocationDetailsAcrossTwoInvoices()
    {
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var invoiceA = PurchaseInvoice.Create(id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 300m);
        invoiceA.MarkPosted(Guid.NewGuid());
        var invoiceB = PurchaseInvoice.Create(id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 16), payable.Id, expense.Id, 100m);
        invoiceB.MarkPosted(Guid.NewGuid());

        var journalEntry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriod.Id, new DateOnly(2026, 1, 20), null);
        journalEntry.AddLine(JournalEntryLine.Create(payable.Id, 300m, 0m, "USD", 1m, 300m, 0m));
        journalEntry.AddLine(JournalEntryLine.Create(payable.Id, 100m, 0m, "USD", 1m, 100m, 0m));
        journalEntry.AddLine(JournalEntryLine.Create(cash.Id, 0m, 400m, "USD", 1m, 0m, 400m));
        journalEntry.SubmitForApproval();
        journalEntry.Approve();
        journalEntry.Post(DateTimeOffset.UtcNow);

        var payment = SupplierPayment.Create(
            id => $"PMT-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 20), cash.Id, journalEntry.Id);
        payment.AddAllocation(invoiceA.Id, 300m);
        payment.AddAllocation(invoiceB.Id, 100m);

        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.Accounts.AddRange(payable, expense, cash);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.PurchaseInvoices.AddRange(invoiceA, invoiceB);
        _fixture.DbContext.JournalEntries.Add(journalEntry);
        _fixture.DbContext.SupplierPayments.Add(payment);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListSupplierPaymentsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal("SUP1", dto.SupplierCode);
        Assert.Equal("Acme Supplies", dto.SupplierName);
        Assert.Equal(400m, dto.Amount);
        Assert.Equal(2, dto.Allocations.Count);
        Assert.Contains(dto.Allocations, a => a.PurchaseInvoiceNumber == invoiceA.Number && a.Amount == 300m);
        Assert.Contains(dto.Allocations, a => a.PurchaseInvoiceNumber == invoiceB.Number && a.Amount == 100m);
    }

    [Fact]
    public async Task Handle_AdvanceWithRefundIssued_ReflectsRemainingCreditNetOfRefund()
    {
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var advanceAccount = Account.Create("1300", "Supplier Advances", AccountType.Asset, isPostingAccount: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var journalEntry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriod.Id, new DateOnly(2026, 1, 10), null);
        journalEntry.AddLine(JournalEntryLine.Create(advanceAccount.Id, 300m, 0m, "USD", 1m, 300m, 0m));
        journalEntry.AddLine(JournalEntryLine.Create(cash.Id, 0m, 300m, "USD", 1m, 0m, 300m));
        journalEntry.SubmitForApproval();
        journalEntry.Approve();
        journalEntry.Post(DateTimeOffset.UtcNow);

        var payment = SupplierPayment.Create(
            id => $"PMT-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 10), cash.Id, journalEntry.Id,
            unappliedAmount: 300m, advanceAccountId: advanceAccount.Id);
        payment.RefundCredit(cash.Id, 120m);

        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.Accounts.AddRange(cash, advanceAccount);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.JournalEntries.Add(journalEntry);
        _fixture.DbContext.SupplierPayments.Add(payment);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListSupplierPaymentsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal(180m, dto.RemainingCredit);
    }

    public void Dispose() => _fixture.Dispose();
}
