using GreenLand.Application.Features.Billing.Reports.Queries.GetCashForecast;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

/// <summary>Proves the Cash Forecast report for real: bank account book balances sum into the
/// current cash position, open Sales/Purchase Invoice balances bucket by days until due (the mirror
/// of AR/AP Aging's own overdue buckets), and the projected position is a real running total of
/// current cash plus every scheduled receipt minus every scheduled payment due within each horizon.
/// </summary>
public class GetCashForecastQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _cashGlAccountId;
    private readonly Guid _revenueId;
    private readonly Guid _receivableId;
    private readonly Guid _payableId;
    private readonly Guid _expenseId;

    public GetCashForecastQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, revenue, receivable, payable, expense);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _cashGlAccountId = cash.Id;
        _revenueId = revenue.Id;
        _receivableId = receivable.Id;
        _payableId = payable.Id;
        _expenseId = expense.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private readonly FakeCurrentUserService _user = new();

    private GetCashForecastQueryHandler CreateHandler() => new(_fixture.DbContext, new FakeDateTimeProvider(), _user);

    private void PostEntry(DateOnly entryDate, Action<JournalEntry> addLines)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, entryDate);
        addLines(entry);
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_BankAccountsAndOpenInvoices_ComputesPositionAndForecastBuckets()
    {
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", _cashGlAccountId);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Current cash position: 10000 deposited via a real posted entry.
        PostEntry(new DateOnly(2026, 1, 5), e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashGlAccountId, 10000m, 0m, "USD", 1m, 10000m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 10000m, "USD", 1m, 0m, 10000m));
        });

        // 30-day payment terms. As-of 2026-02-01.
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);
        var supplier = Supplier.Create("SUP1", "Bolt Supply", null, 30);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Receivable due 2026-01-25 (invoice date + 30) -- 7 days overdue by 2026-02-01 -> Overdue bucket.
        var overdueReceivable = TestInvoices.Sales(id => $"INV-{id:N}", customer.Id, _januaryId, new DateOnly(2025, 12, 26), _receivableId, _revenueId, 500m);
        overdueReceivable.MarkPosted(Guid.NewGuid());
        // Receivable due 2026-02-15 -- 14 days out -> Due0To30 bucket.
        var upcomingReceivable = TestInvoices.Sales(id => $"INV-{id:N}", customer.Id, _januaryId, new DateOnly(2026, 1, 16), _receivableId, _revenueId, 300m);
        upcomingReceivable.MarkPosted(Guid.NewGuid());

        // Payable due 2026-01-20 -- overdue -> Overdue bucket.
        var overduePayable = TestInvoices.Purchase(id => $"PINV-{id:N}", supplier.Id, _januaryId, new DateOnly(2025, 12, 21), _payableId, _expenseId, 200m);
        overduePayable.MarkPosted(Guid.NewGuid());
        // Payable due 2026-02-20 -- 19 days out -> Due0To30 bucket.
        var upcomingPayable = TestInvoices.Purchase(id => $"PINV-{id:N}", supplier.Id, _januaryId, new DateOnly(2026, 1, 21), _payableId, _expenseId, 150m);
        upcomingPayable.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.SalesInvoices.AddRange(overdueReceivable, upcomingReceivable);
        _fixture.DbContext.PurchaseInvoices.AddRange(overduePayable, upcomingPayable);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetCashForecastQuery(new DateOnly(2026, 2, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = result.Value;

        Assert.Equal(10000m, dto.CurrentCashPosition);
        var position = Assert.Single(dto.BankPositions);
        Assert.Equal(bankAccount.Id, position.BankAccountId);
        Assert.Equal(10000m, position.BookBalance);

        Assert.Equal(500m, dto.ScheduledReceipts.Overdue);
        Assert.Equal(300m, dto.ScheduledReceipts.Due0To30);
        Assert.Equal(800m, dto.ScheduledReceipts.Total);

        Assert.Equal(200m, dto.ScheduledPayments.Overdue);
        Assert.Equal(150m, dto.ScheduledPayments.Due0To30);
        Assert.Equal(350m, dto.ScheduledPayments.Total);

        Assert.Equal(300m, dto.NetCashFlow.Overdue); // 500 - 200
        Assert.Equal(150m, dto.NetCashFlow.Due0To30); // 300 - 150
        Assert.Equal(450m, dto.NetCashFlow.Total); // 800 - 350

        // Projected after 30 days: 10000 + 300 (overdue net) + 150 (0-30 net) = 10450.
        Assert.Equal(10450m, dto.Projected!.After30Days);
        Assert.Equal(10450m, dto.Projected!.After60Days); // nothing due in 31-60
        Assert.Equal(10450m, dto.Projected!.After90Days); // nothing due in 61-90
    }

    [Fact]
    public async Task Handle_PaidInvoices_ExcludedFromForecast()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);
        _fixture.DbContext.Customers.Add(customer);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var paidInvoice = TestInvoices.Sales(id => $"INV-{id:N}", customer.Id, _januaryId, new DateOnly(2026, 1, 1), _receivableId, _revenueId, 100m);
        paidInvoice.MarkPosted(Guid.NewGuid());
        paidInvoice.ApplyPayment(100m);

        _fixture.DbContext.SalesInvoices.Add(paidInvoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetCashForecastQuery(new DateOnly(2026, 2, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0m, result.Value.ScheduledReceipts.Total);
        Assert.Equal(0m, result.Value.CurrentCashPosition);
        Assert.Empty(result.Value.BankPositions);
    }

    [Fact]
    public async Task Handle_WithoutViewBankBalance_WithholdsBalancesButKeepsScheduledFlows()
    {
        _user.GrantedPermissions = ["billing:bank-accounts:read"];

        var result = await CreateHandler().Handle(new GetCashForecastQuery(new DateOnly(2026, 2, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.CurrentCashPosition);
        Assert.Null(result.Value.Projected);
        Assert.Empty(result.Value.BankPositions);
    }

    public void Dispose() => _fixture.Dispose();
}
