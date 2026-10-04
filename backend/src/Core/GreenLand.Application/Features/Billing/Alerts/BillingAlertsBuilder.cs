using System.Globalization;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.InventoryPosting;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Alerts;

/// <summary>
/// Works out what needs attention in Billing (spec §100) for someone holding the given permissions. Taking a permission
/// test rather than the current user lets the same rules serve a person looking at the Alerts page and the background job
/// that notifies people who are not signed in.
/// </summary>
public sealed class BillingAlertsBuilder(IApplicationDbContext dbContext)
{
    /// <summary>How far ahead a payment or cheque counts as "due" rather than merely upcoming.</summary>
    public const int DueSoonDays = 7;

    /// <summary>The permissions that unlock an alert section; a user holding none of them has nothing to be told.</summary>
    public static readonly IReadOnlyList<string> AlertPermissions =
    [
        "billing:sales-invoices:read", "billing:purchase-invoices:read", "billing:cheques:read",
        "billing:journal-entries:approve", "billing:inventory-posting:read",
    ];

    /// <summary>The permission that unlocks each kind of alert, so a person is only offered (and told about) what they can see.</summary>
    public static readonly IReadOnlyDictionary<string, string> PermissionForAlertType = new Dictionary<string, string>
    {
        [BillingAlertTypes.InvoiceOverdue] = "billing:sales-invoices:read",
        [BillingAlertTypes.CreditLimitExceeded] = "billing:sales-invoices:read",
        [BillingAlertTypes.SupplierPaymentDue] = "billing:purchase-invoices:read",
        [BillingAlertTypes.ChequeDue] = "billing:cheques:read",
        [BillingAlertTypes.ApprovalWaiting] = "billing:journal-entries:approve",
        [BillingAlertTypes.UnpostedInventoryCost] = "billing:inventory-posting:read",
    };

    private const int ItemsPerAlert = 8;

    public async Task<IReadOnlyList<BillingAlertDto>> BuildAsync(
        Func<string, bool> hasPermission, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var alerts = new List<BillingAlertDto>();

        if (hasPermission("billing:sales-invoices:read"))
        {
            AddIfAny(alerts, await OverdueInvoicesAsync(today, cancellationToken));
            AddIfAny(alerts, await CreditLimitsAsync(cancellationToken));
        }

        if (hasPermission("billing:purchase-invoices:read"))
            AddIfAny(alerts, await SupplierPaymentsDueAsync(today, cancellationToken));

        if (hasPermission("billing:cheques:read"))
            AddIfAny(alerts, await ChequesDueAsync(today, cancellationToken));

        if (hasPermission("billing:journal-entries:approve"))
            AddIfAny(alerts, await ApprovalsWaitingAsync(cancellationToken));

        if (hasPermission("billing:inventory-posting:read"))
            AddIfAny(alerts, await UnpostedInventoryCostAsync(cancellationToken));

        return alerts
            .OrderBy(a => a.Severity == BillingAlertSeverity.High ? 0 : 1)
            .ThenBy(a => a.Type, StringComparer.Ordinal)
            .ToList();
    }

    private static void AddIfAny(List<BillingAlertDto> alerts, BillingAlertDto? alert)
    {
        if (alert is not null)
            alerts.Add(alert);
    }

    private static string Money(decimal value) => value.ToString("N2", CultureInfo.InvariantCulture);

    private async Task<BillingAlertDto?> OverdueInvoicesAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var open = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.Status == SalesInvoiceStatus.Posted || i.Status == SalesInvoiceStatus.PartiallyPaid)
            .ToListAsync(cancellationToken);

        var customerIds = open.Select(i => i.CustomerId).Distinct().ToList();
        var customers = await dbContext.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var overdue = open
            .Where(i => i.Balance > 0)
            .Select(i => (Invoice: i, Customer: customers[i.CustomerId], DaysOverdue: today.DayNumber - i.InvoiceDate.AddDays(customers[i.CustomerId].PaymentTermsDays).DayNumber))
            .Where(x => x.DaysOverdue > 0)
            .OrderByDescending(x => x.DaysOverdue)
            .ToList();

        if (overdue.Count == 0)
            return null;

        var oldest = overdue[0].DaysOverdue;

        return new BillingAlertDto(
            BillingAlertTypes.InvoiceOverdue,
            oldest > 60 ? BillingAlertSeverity.High : BillingAlertSeverity.Medium,
            "Overdue sales invoices",
            $"{overdue.Count} invoice(s) are past their due date; the oldest is {oldest} day(s) overdue.",
            overdue.Count,
            overdue.Sum(x => x.Invoice.BaseBalance),
            overdue.Take(ItemsPerAlert)
                .Select(x => new BillingAlertItemDto(
                    $"{x.Invoice.Number} — {x.Customer.Name}", $"{x.DaysOverdue} day(s) overdue", x.Invoice.BaseBalance, "SalesInvoice", x.Invoice.Id))
                .ToList());
    }

    private async Task<BillingAlertDto?> CreditLimitsAsync(CancellationToken cancellationToken)
    {
        var limited = await dbContext.Customers.AsNoTracking().Where(c => c.CreditLimit > 0).ToListAsync(cancellationToken);

        if (limited.Count == 0)
            return null;

        var ids = limited.Select(c => c.Id).ToList();
        var balances = (await dbContext.SalesInvoices.AsNoTracking()
                .Where(i => ids.Contains(i.CustomerId) && (i.Status == SalesInvoiceStatus.Posted || i.Status == SalesInvoiceStatus.PartiallyPaid))
                .ToListAsync(cancellationToken))
            .GroupBy(i => i.CustomerId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.BaseBalance));

        var over = limited
            .Select(c => (Customer: c, Balance: balances.GetValueOrDefault(c.Id)))
            .Where(x => x.Balance > x.Customer.CreditLimit)
            .OrderByDescending(x => x.Balance - x.Customer.CreditLimit)
            .ToList();

        if (over.Count == 0)
            return null;

        return new BillingAlertDto(
            BillingAlertTypes.CreditLimitExceeded, BillingAlertSeverity.High,
            "Customers over their credit limit",
            $"{over.Count} customer(s) owe more than their credit limit allows.",
            over.Count,
            over.Sum(x => x.Balance - x.Customer.CreditLimit),
            over.Take(ItemsPerAlert)
                .Select(x => new BillingAlertItemDto(
                    $"{x.Customer.Code} — {x.Customer.Name}", $"owes {Money(x.Balance)} against a limit of {Money(x.Customer.CreditLimit)}",
                    x.Balance - x.Customer.CreditLimit, "Customer", x.Customer.Id))
                .ToList());
    }

    private async Task<BillingAlertDto?> SupplierPaymentsDueAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var open = await dbContext.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status == PurchaseInvoiceStatus.Posted || i.Status == PurchaseInvoiceStatus.PartiallyPaid)
            .ToListAsync(cancellationToken);

        var supplierIds = open.Select(i => i.SupplierId).Distinct().ToList();
        var suppliers = await dbContext.BillingSuppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var due = open
            .Where(i => i.Balance > 0)
            .Select(i =>
            {
                var dueDate = i.InvoiceDate.AddDays(suppliers[i.SupplierId].PaymentTermsDays);
                return (Invoice: i, Supplier: suppliers[i.SupplierId], DueDate: dueDate, DaysUntilDue: dueDate.DayNumber - today.DayNumber);
            })
            .Where(x => x.DaysUntilDue <= DueSoonDays)
            .OrderBy(x => x.DaysUntilDue)
            .ToList();

        if (due.Count == 0)
            return null;

        var overdue = due.Count(x => x.DaysUntilDue < 0);

        return new BillingAlertDto(
            BillingAlertTypes.SupplierPaymentDue,
            overdue > 0 ? BillingAlertSeverity.High : BillingAlertSeverity.Medium,
            "Supplier payments due",
            overdue > 0
                ? $"{due.Count} supplier invoice(s) fall due within {DueSoonDays} days; {overdue} already overdue."
                : $"{due.Count} supplier invoice(s) fall due within {DueSoonDays} days.",
            due.Count,
            due.Sum(x => x.Invoice.BaseBalance),
            due.Take(ItemsPerAlert)
                .Select(x => new BillingAlertItemDto(
                    $"{x.Invoice.Number} — {x.Supplier.Name}",
                    x.DaysUntilDue < 0 ? $"{-x.DaysUntilDue} day(s) overdue" : x.DaysUntilDue == 0 ? "due today" : $"due in {x.DaysUntilDue} day(s)",
                    x.Invoice.BaseBalance, "PurchaseInvoice", x.Invoice.Id))
                .ToList());
    }

    private async Task<BillingAlertDto?> ChequesDueAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var horizon = today.AddDays(DueSoonDays);

        var due = (await dbContext.Cheques.AsNoTracking()
                .Where(c => (c.Status == ChequeStatus.Recorded || c.Status == ChequeStatus.Deposited) && c.DueDate != null)
                .ToListAsync(cancellationToken))
            .Where(c => c.DueDate!.Value <= horizon)
            .OrderBy(c => c.DueDate)
            .ToList();

        if (due.Count == 0)
            return null;

        var overdue = due.Count(c => c.DueDate!.Value < today);

        return new BillingAlertDto(
            BillingAlertTypes.ChequeDue,
            overdue > 0 ? BillingAlertSeverity.High : BillingAlertSeverity.Medium,
            "Cheques due",
            overdue > 0
                ? $"{due.Count} cheque(s) reach their date within {DueSoonDays} days; {overdue} already past it and not yet cleared."
                : $"{due.Count} cheque(s) reach their date within {DueSoonDays} days.",
            due.Count,
            due.Sum(c => c.Amount),
            due.Take(ItemsPerAlert)
                .Select(c =>
                {
                    var days = c.DueDate!.Value.DayNumber - today.DayNumber;
                    var when = days < 0 ? $"{-days} day(s) past its date" : days == 0 ? "dated today" : $"dated in {days} day(s)";

                    return new BillingAlertItemDto(
                        $"{c.ChequeNumber} — {c.CounterpartyName} ({(c.Direction == ChequeDirection.Incoming ? "incoming" : "outgoing")})",
                        $"{when}, {c.Status.ToString().ToLowerInvariant()}", c.Amount, "Cheque", c.Id);
                })
                .ToList());
    }

    private async Task<BillingAlertDto?> ApprovalsWaitingAsync(CancellationToken cancellationToken)
    {
        var waiting = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => e.Status == JournalEntryStatus.PendingApproval)
            .ToListAsync(cancellationToken);

        if (waiting.Count == 0)
            return null;

        return new BillingAlertDto(
            BillingAlertTypes.ApprovalWaiting, BillingAlertSeverity.Medium,
            "Journal entries waiting for approval",
            $"{waiting.Count} journal entr{(waiting.Count == 1 ? "y is" : "ies are")} waiting for someone to approve.",
            waiting.Count, null,
            waiting.OrderBy(e => e.EntryDate).ThenBy(e => e.Number, StringComparer.Ordinal).Take(ItemsPerAlert)
                .Select(e => new BillingAlertItemDto(
                    e.Number, $"dated {e.EntryDate:yyyy-MM-dd}{(string.IsNullOrWhiteSpace(e.Description) ? string.Empty : $" — {e.Description}")}",
                    null, "JournalEntry", e.Id))
                .ToList());
    }

    private async Task<BillingAlertDto?> UnpostedInventoryCostAsync(CancellationToken cancellationToken)
    {
        var events = await UnpostedInventoryCostEvents.LoadAsync(dbContext, 1000, cancellationToken);

        if (events.Count == 0)
            return null;

        return new BillingAlertDto(
            BillingAlertTypes.UnpostedInventoryCost, BillingAlertSeverity.High,
            "Stock movements missing from the ledger",
            $"{events.Count} stock movement(s) were valued by Inventory but never reached the general ledger, so it does not yet reflect them.",
            events.Count, null, []);
    }
}
