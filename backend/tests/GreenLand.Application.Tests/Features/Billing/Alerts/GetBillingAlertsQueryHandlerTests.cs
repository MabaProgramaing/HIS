using GreenLand.Application.Features.Billing.Alerts;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Alerts;

/// <summary>
/// Spec §100: what needs attention, worked out from live data. Dates are pinned to 2026-09-21 so "overdue" and
/// "due within a week" mean the same thing on every run.
/// </summary>
public class GetBillingAlertsQueryHandlerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _user = new();
    private readonly MutableDateTimeProvider _clock = new(Now);

    public GetBillingAlertsQueryHandlerTests()
    {
        // Only the columns the alerts read matter here, not the accounts and periods a real posting would need.
        _fixture.DbContext.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
    }

    public void Dispose() => _fixture.Dispose();

    private Task<BillingAlertsDto> AlertsAsync() =>
        new GetBillingAlertsQueryHandler(new BillingAlertsBuilder(_fixture.DbContext), _user, _clock).Handle(new GetBillingAlertsQuery(), CancellationToken.None)
            .ContinueWith(t => t.Result.Value);

    private Customer AddCustomer(string code, decimal creditLimit = 0m, int terms = 30)
    {
        var customer = Customer.Create(code, $"Customer {code}", null, creditLimit, terms);
        _fixture.DbContext.Customers.Add(customer);
        return customer;
    }

    private SalesInvoice AddPostedInvoice(Customer customer, DateOnly date, decimal amount, decimal paid = 0m)
    {
        var invoice = SalesInvoice.Create(id => $"INV-{id:N}", customer.Id, Guid.NewGuid(), date, Guid.NewGuid(), Guid.NewGuid(), amount);
        invoice.MarkPosted(Guid.NewGuid());

        if (paid > 0)
            invoice.ApplyPayment(paid);

        _fixture.DbContext.SalesInvoices.Add(invoice);
        return invoice;
    }

    private PurchaseInvoice AddPostedPurchase(Supplier supplier, DateOnly date, decimal amount)
    {
        var invoice = PurchaseInvoice.Create(id => $"PINV-{id:N}", supplier.Id, Guid.NewGuid(), date, Guid.NewGuid(), Guid.NewGuid(), amount);
        invoice.MarkPosted(Guid.NewGuid());
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        return invoice;
    }

    private Cheque AddCheque(ChequeDirection direction, string number, DateOnly? due, decimal amount = 250m)
    {
        var cheque = direction == ChequeDirection.Outgoing
            ? Cheque.CreateOutgoing(id => $"CHQ-{id:N}", number, Guid.NewGuid(), "Acme Supplies", amount, new DateOnly(2026, 9, 1), due, Guid.NewGuid(), Guid.NewGuid())
            : Cheque.CreateIncoming(id => $"CHQ-{id:N}", number, Guid.NewGuid(), "A Customer", amount, new DateOnly(2026, 9, 1), due, Guid.NewGuid());
        _fixture.DbContext.Cheques.Add(cheque);
        return cheque;
    }

    private async Task SaveAsync() => await _fixture.DbContext.SaveChangesAsync();

    [Fact]
    public async Task WhenNothingNeedsAttention_ThereAreNoAlerts()
    {
        var customer = AddCustomer("C1");
        AddPostedInvoice(customer, new DateOnly(2026, 9, 15), 100m);
        await SaveAsync();

        var result = await AlertsAsync();

        Assert.Empty(result.Alerts);
        Assert.Equal(0, result.Total);
        Assert.Equal(Now, result.GeneratedAt);
    }

    [Fact]
    public async Task AnInvoicePastItsTerms_IsOverdue_WorstFirst_AndTheOldestSetsTheSeverity()
    {
        var customer = AddCustomer("C1", terms: 30);
        var old = AddPostedInvoice(customer, new DateOnly(2026, 6, 1), 500m);      // due 07-01: 82 days
        AddPostedInvoice(customer, new DateOnly(2026, 8, 10), 200m);               // due 09-09: 12 days
        AddPostedInvoice(customer, new DateOnly(2026, 9, 1), 900m);                // due 10-01: not yet
        await SaveAsync();

        var alert = Assert.Single((await AlertsAsync()).Alerts);

        Assert.Equal(BillingAlertTypes.InvoiceOverdue, alert.Type);
        Assert.Equal(BillingAlertSeverity.High, alert.Severity);
        Assert.Equal(2, alert.Count);
        Assert.Equal(700m, alert.Amount);
        Assert.Contains("82", alert.Detail);
        Assert.Equal(old.Id, alert.Items[0].ReferenceId);
        Assert.Equal("SalesInvoice", alert.Items[0].ReferenceType);
        Assert.Equal("82 day(s) overdue", alert.Items[0].Detail);
    }

    [Fact]
    public async Task ARecentlyOverdueInvoice_IsOnlyMedium()
    {
        var customer = AddCustomer("C1", terms: 30);
        AddPostedInvoice(customer, new DateOnly(2026, 8, 10), 200m);
        await SaveAsync();

        Assert.Equal(BillingAlertSeverity.Medium, Assert.Single((await AlertsAsync()).Alerts).Severity);
    }

    [Fact]
    public async Task OverdueMeansWhatIsStillOwed_ASettledInvoiceNeverCounts_AndAPartPaidOneCountsItsBalance()
    {
        var customer = AddCustomer("C1", terms: 0);
        AddPostedInvoice(customer, new DateOnly(2026, 8, 1), 300m, paid: 300m);
        AddPostedInvoice(customer, new DateOnly(2026, 8, 1), 300m, paid: 100m);
        await SaveAsync();

        var alert = Assert.Single((await AlertsAsync()).Alerts);

        Assert.Equal(1, alert.Count);
        Assert.Equal(200m, alert.Amount);
    }

    [Fact]
    public async Task ACustomerOverTheirLimit_IsFlagged_ByHowMuchOver_AndNoLimitMeansNoAlert()
    {
        var limited = AddCustomer("LIM", creditLimit: 100m);
        var unlimited = AddCustomer("FREE", creditLimit: 0m);
        AddPostedInvoice(limited, new DateOnly(2026, 9, 15), 300m);
        AddPostedInvoice(unlimited, new DateOnly(2026, 9, 15), 99_999m);
        await SaveAsync();

        var alert = Assert.Single((await AlertsAsync()).Alerts);

        Assert.Equal(BillingAlertTypes.CreditLimitExceeded, alert.Type);
        Assert.Equal(BillingAlertSeverity.High, alert.Severity);
        Assert.Equal(1, alert.Count);
        Assert.Equal(200m, alert.Amount);
        Assert.Contains("LIM", alert.Items[0].Label);
    }

    [Fact]
    public async Task SupplierInvoices_FallingDueWithinAWeek_OrAlreadyOverdue_AreFlagged_AndLaterOnesAreNot()
    {
        var supplier = Supplier.Create("SUP-1", "Acme Supplies", null, 30);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        AddPostedPurchase(supplier, new DateOnly(2026, 8, 25), 400m);   // due 09-24: in 3 days
        AddPostedPurchase(supplier, new DateOnly(2026, 8, 1), 100m);    // due 08-31: 21 days overdue
        AddPostedPurchase(supplier, new DateOnly(2026, 9, 10), 999m);   // due 10-10: later
        await SaveAsync();

        var alert = Assert.Single((await AlertsAsync()).Alerts);

        Assert.Equal(BillingAlertTypes.SupplierPaymentDue, alert.Type);
        Assert.Equal(BillingAlertSeverity.High, alert.Severity);
        Assert.Equal(2, alert.Count);
        Assert.Equal(500m, alert.Amount);
        Assert.Equal("21 day(s) overdue", alert.Items[0].Detail);
        Assert.Equal("due in 3 day(s)", alert.Items[1].Detail);
    }

    [Fact]
    public async Task SupplierInvoicesDueSoonButNotLate_AreOnlyMedium()
    {
        var supplier = Supplier.Create("SUP-1", "Acme Supplies", null, 30);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        AddPostedPurchase(supplier, new DateOnly(2026, 8, 25), 400m);
        await SaveAsync();

        Assert.Equal(BillingAlertSeverity.Medium, Assert.Single((await AlertsAsync()).Alerts).Severity);
    }

    [Fact]
    public async Task ChequesReachingTheirDate_AreFlagged_ButNotClearedOnesUndatedOnesOrFarOffOnes()
    {
        AddCheque(ChequeDirection.Outgoing, "1001", new DateOnly(2026, 9, 25));   // in 4 days
        AddCheque(ChequeDirection.Outgoing, "1002", new DateOnly(2026, 9, 18));   // 3 days past
        AddCheque(ChequeDirection.Incoming, "2001", new DateOnly(2026, 9, 30));   // 9 days: outside the window
        AddCheque(ChequeDirection.Outgoing, "1003", null);                        // undated
        var cleared = AddCheque(ChequeDirection.Outgoing, "1004", new DateOnly(2026, 9, 22));
        cleared.Clear();
        await SaveAsync();

        var alert = Assert.Single((await AlertsAsync()).Alerts);

        Assert.Equal(BillingAlertTypes.ChequeDue, alert.Type);
        Assert.Equal(BillingAlertSeverity.High, alert.Severity);
        Assert.Equal(2, alert.Count);
        Assert.Equal(500m, alert.Amount);
        Assert.Contains("1002", alert.Items[0].Label);
        Assert.Contains("3 day(s) past its date", alert.Items[0].Detail);
    }

    [Fact]
    public async Task JournalEntriesWaitingForApproval_AreFlagged_OnlyForSomeoneWhoCanApprove()
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", Guid.NewGuid(), new DateOnly(2026, 9, 10), "Month-end accrual");
        entry.AddLine(JournalEntryLine.Create(Guid.NewGuid(), 100m, 0m, "USD", 1m, 100m, 0m));
        entry.AddLine(JournalEntryLine.Create(Guid.NewGuid(), 0m, 100m, "USD", 1m, 0m, 100m));
        entry.SubmitForApproval();
        _fixture.DbContext.JournalEntries.Add(entry);
        await SaveAsync();

        var asApprover = Assert.Single((await AlertsAsync()).Alerts);
        Assert.Equal(BillingAlertTypes.ApprovalWaiting, asApprover.Type);
        Assert.Contains("Month-end accrual", asApprover.Items[0].Detail);

        _user.GrantedPermissions = ["billing:journal-entries:read"];
        Assert.Empty((await AlertsAsync()).Alerts);
    }

    /// <summary>The feed must not reveal what the screens behind it would refuse.</summary>
    [Fact]
    public async Task EachSection_IsOnlyShownToSomeoneWhoCouldOpenTheRecordsBehindIt()
    {
        var customer = AddCustomer("C1", creditLimit: 10m);
        AddPostedInvoice(customer, new DateOnly(2026, 6, 1), 500m);
        var supplier = Supplier.Create("SUP-1", "Acme Supplies", null, 30);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        AddPostedPurchase(supplier, new DateOnly(2026, 8, 1), 100m);
        AddCheque(ChequeDirection.Outgoing, "1001", new DateOnly(2026, 9, 25));
        await SaveAsync();

        _user.GrantedPermissions = [];
        Assert.Empty((await AlertsAsync()).Alerts);

        _user.GrantedPermissions = ["billing:sales-invoices:read"];
        Assert.Equal(
            [BillingAlertTypes.CreditLimitExceeded, BillingAlertTypes.InvoiceOverdue],
            (await AlertsAsync()).Alerts.Select(a => a.Type).OrderBy(t => t, StringComparer.Ordinal).ToArray());

        _user.GrantedPermissions = ["billing:purchase-invoices:read"];
        Assert.Equal(BillingAlertTypes.SupplierPaymentDue, Assert.Single((await AlertsAsync()).Alerts).Type);

        _user.GrantedPermissions = ["billing:cheques:read"];
        Assert.Equal(BillingAlertTypes.ChequeDue, Assert.Single((await AlertsAsync()).Alerts).Type);
    }

    [Fact]
    public async Task HighSeverityComesFirst_AndTotalCountsEverything()
    {
        var customer = AddCustomer("C1", terms: 30);
        AddPostedInvoice(customer, new DateOnly(2026, 8, 10), 200m);               // Medium
        AddCheque(ChequeDirection.Outgoing, "1002", new DateOnly(2026, 9, 18));   // High
        await SaveAsync();

        var result = await AlertsAsync();

        Assert.Equal([BillingAlertTypes.ChequeDue, BillingAlertTypes.InvoiceOverdue], result.Alerts.Select(a => a.Type).ToArray());
        Assert.Equal(2, result.Total);
    }

    [Fact]
    public async Task OnlyTheMostUrgentItemsAreListed_ButTheCountIsComplete()
    {
        var customer = AddCustomer("C1", terms: 0);

        for (var i = 1; i <= 12; i++)
            AddPostedInvoice(customer, new DateOnly(2026, 9, 21).AddDays(-i), 10m * i);

        await SaveAsync();

        var alert = Assert.Single((await AlertsAsync()).Alerts);

        Assert.Equal(12, alert.Count);
        Assert.Equal(8, alert.Items.Count);
        Assert.Equal("12 day(s) overdue", alert.Items[0].Detail);
    }
}
