using GreenLand.Application.Features.Billing.CustomerPayments.Queries.ListCustomerPayments;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.CustomerPayments;

public class ListCustomerPaymentsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private ListCustomerPaymentsQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_ReturnsPaymentWithAllocationDetailsAcrossTwoInvoices()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var invoiceA = SalesInvoice.Create(id => $"INV-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m);
        invoiceA.MarkPosted(Guid.NewGuid());
        var invoiceB = SalesInvoice.Create(id => $"INV-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 16), receivable.Id, revenue.Id, 200m);
        invoiceB.MarkPosted(Guid.NewGuid());

        var journalEntry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriod.Id, new DateOnly(2026, 1, 20), null);
        journalEntry.AddLine(JournalEntryLine.Create(cash.Id, 700m, 0m, "USD", 1m, 700m, 0m));
        journalEntry.AddLine(JournalEntryLine.Create(receivable.Id, 0m, 500m, "USD", 1m, 0m, 500m));
        journalEntry.AddLine(JournalEntryLine.Create(receivable.Id, 0m, 200m, "USD", 1m, 0m, 200m));
        journalEntry.SubmitForApproval();
        journalEntry.Approve();
        journalEntry.Post(DateTimeOffset.UtcNow);

        var payment = CustomerPayment.Create(
            id => $"RCPT-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 20), cash.Id, journalEntry.Id);
        payment.AddAllocation(invoiceA.Id, 500m);
        payment.AddAllocation(invoiceB.Id, 200m);

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, cash);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.SalesInvoices.AddRange(invoiceA, invoiceB);
        _fixture.DbContext.JournalEntries.Add(journalEntry);
        _fixture.DbContext.CustomerPayments.Add(payment);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListCustomerPaymentsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal("CUST1", dto.CustomerCode);
        Assert.Equal("Acme Corp", dto.CustomerName);
        Assert.Equal(700m, dto.Amount);
        Assert.Equal(2, dto.Allocations.Count);
        Assert.Contains(dto.Allocations, a => a.SalesInvoiceNumber == invoiceA.Number && a.Amount == 500m);
        Assert.Contains(dto.Allocations, a => a.SalesInvoiceNumber == invoiceB.Number && a.Amount == 200m);
    }

    [Fact]
    public async Task Handle_AdvanceWithRefundIssued_ReflectsRemainingCreditNetOfRefund()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var advanceAccount = Account.Create("2200", "Customer Advances", AccountType.Liability, isPostingAccount: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var journalEntry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriod.Id, new DateOnly(2026, 1, 10), null);
        journalEntry.AddLine(JournalEntryLine.Create(cash.Id, 500m, 0m, "USD", 1m, 500m, 0m));
        journalEntry.AddLine(JournalEntryLine.Create(advanceAccount.Id, 0m, 500m, "USD", 1m, 0m, 500m));
        journalEntry.SubmitForApproval();
        journalEntry.Approve();
        journalEntry.Post(DateTimeOffset.UtcNow);

        var payment = CustomerPayment.Create(
            id => $"RCPT-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 10), cash.Id, journalEntry.Id,
            unappliedAmount: 500m, advanceAccountId: advanceAccount.Id);
        payment.RefundCredit(cash.Id, 200m);

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.Accounts.AddRange(cash, advanceAccount);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.JournalEntries.Add(journalEntry);
        _fixture.DbContext.CustomerPayments.Add(payment);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListCustomerPaymentsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal(300m, dto.RemainingCredit);
    }

    public void Dispose() => _fixture.Dispose();
}
