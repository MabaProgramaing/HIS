using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Credit;

/// <summary>
/// A customer's credit position (spec §13). <paramref name="Exposure"/> is what they owe plus what the business has
/// committed to sell them: open invoice balances and the un-invoiced value of confirmed sales orders.
/// <paramref name="OverdueAmount"/> is the part of the outstanding invoices already past due -- shown, not added again.
/// </summary>
/// <param name="AvailableCredit">Limit less exposure; null when the customer has no limit.</param>
public sealed record CreditExposureDto(
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    decimal CreditLimit,
    bool HasLimit,
    CreditLimitAction? CustomerAction,
    CreditLimitAction EffectiveAction,
    decimal OutstandingInvoices,
    decimal OverdueAmount,
    decimal OpenOrders,
    decimal Exposure,
    decimal? AvailableCredit,
    bool IsOverLimit);

public enum CreditCheckVerdict
{
    NoLimit = 1,
    WithinLimit = 2,
    Warn = 3,

    /// <summary>Over the limit, but an approval or override already covers this document at this amount.</summary>
    Covered = 4,
    Blocked = 5,
    ApprovalRequired = 6,
    ApprovalPending = 7,
}

public sealed record CreditCheckDto(
    CreditExposureDto Exposure,
    decimal DocumentAmount,
    decimal ProjectedExposure,
    CreditCheckVerdict Verdict,
    bool CanOverride);

/// <summary>
/// The Credit Management Engine (spec §13, §124): computes exposure and decides whether a sales order or invoice
/// may go ahead. Each document is checked against the exposure *without itself*, so checking the same order at
/// submission and again at confirmation does not count it twice. Handlers build one per request, the way they
/// build an <c>InvoicePricingResolver</c>.
/// </summary>
public sealed class CreditControl(IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
{
    public const string OverridePermission = "billing:credit:override";

    /// <summary>Orders the business is committed to but has not yet billed in full. Draft, submitted and
    /// pending orders are not commitments yet; each is checked on its own way through.</summary>
    private static readonly SalesOrderStatus[] OpenOrderStatuses =
    [
        SalesOrderStatus.Confirmed, SalesOrderStatus.Reserved, SalesOrderStatus.PartiallyDelivered, SalesOrderStatus.Delivered,
    ];

    public async Task<IReadOnlyList<CreditExposureDto>> ExposuresAsync(
        IReadOnlyCollection<Guid>? customerIds, CancellationToken cancellationToken,
        CreditDocumentType? excludeType = null, Guid? excludeId = null)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var policyAction = await dbContext.CreditControlPolicies.AsNoTracking()
            .Select(p => (CreditLimitAction?)p.LimitAction)
            .FirstOrDefaultAsync(cancellationToken) ?? CreditControlPolicy.DefaultAction;

        var customerQuery = dbContext.Customers.AsNoTracking();
        var invoiceQuery = dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.Status == SalesInvoiceStatus.Posted || i.Status == SalesInvoiceStatus.PartiallyPaid);
        var orderQuery = dbContext.SalesOrders.AsNoTracking().Where(o => OpenOrderStatuses.Contains(o.Status));

        if (customerIds is not null)
        {
            customerQuery = customerQuery.Where(c => customerIds.Contains(c.Id));
            invoiceQuery = invoiceQuery.Where(i => customerIds.Contains(i.CustomerId));
            orderQuery = orderQuery.Where(o => customerIds.Contains(o.CustomerId));
        }

        if (excludeId is { } excluded)
        {
            if (excludeType == CreditDocumentType.SalesInvoice)
                invoiceQuery = invoiceQuery.Where(i => i.Id != excluded);
            else if (excludeType == CreditDocumentType.SalesOrder)
                orderQuery = orderQuery.Where(o => o.Id != excluded);
        }

        var customers = await customerQuery
            .Select(c => new { c.Id, c.Code, c.Name, c.CreditLimit, c.PaymentTermsDays, c.CreditAction })
            .ToListAsync(cancellationToken);

        var invoices = await invoiceQuery
            .Select(i => new { i.CustomerId, i.InvoiceDate, Balance = i.BaseAmount - i.BaseAmountSettled })
            .ToListAsync(cancellationToken);

        var orderLines = await orderQuery
            .SelectMany(o => o.Lines, (o, l) => new { o.CustomerId, o.ExchangeRate, l.Quantity, l.InvoicedQuantity, l.NetAmount, l.TaxAmount })
            .ToListAsync(cancellationToken);

        var invoicesByCustomer = invoices.ToLookup(i => i.CustomerId);

        // A line's value is billed in proportion to its quantity, which is how partial invoicing carries it over; a
        // foreign-currency order counts at the rate it was priced at (exposure is in the base currency).
        var openOrdersByCustomer = orderLines
            .Where(l => l.Quantity > 0 && l.InvoicedQuantity < l.Quantity)
            .GroupBy(l => l.CustomerId)
            .ToDictionary(g => g.Key, g => g.Sum(l => (l.NetAmount + l.TaxAmount) * l.ExchangeRate * (l.Quantity - l.InvoicedQuantity) / l.Quantity));

        return customers.Select(c =>
        {
            var open = invoicesByCustomer[c.Id].ToList();
            var outstanding = open.Sum(i => i.Balance);
            var overdue = open.Where(i => i.InvoiceDate.AddDays(c.PaymentTermsDays) < today).Sum(i => i.Balance);
            var openOrders = Math.Round(openOrdersByCustomer.GetValueOrDefault(c.Id), 4, MidpointRounding.AwayFromZero);
            var exposure = outstanding + openOrders;
            var hasLimit = c.CreditLimit > 0;

            return new CreditExposureDto(
                c.Id, c.Code, c.Name, c.CreditLimit, hasLimit, c.CreditAction, c.CreditAction ?? policyAction,
                outstanding, overdue, openOrders, exposure,
                hasLimit ? c.CreditLimit - exposure : null,
                hasLimit && exposure > c.CreditLimit);
        }).ToList();
    }

    public async Task<CreditExposureDto?> ExposureAsync(
        Guid customerId, CancellationToken cancellationToken, CreditDocumentType? excludeType = null, Guid? excludeId = null) =>
        (await ExposuresAsync([customerId], cancellationToken, excludeType, excludeId)).FirstOrDefault();

    /// <summary>What would happen to a document of <paramref name="amount"/> right now, without changing anything.</summary>
    public async Task<CreditCheckDto?> CheckAsync(
        Guid customerId, CreditDocumentType documentType, Guid? documentId, decimal amount, CancellationToken cancellationToken)
    {
        var exposure = await ExposureAsync(customerId, cancellationToken, documentType, documentId);

        if (exposure is null)
            return null;

        var projected = exposure.Exposure + amount;
        var canOverride = currentUser.HasPermission(OverridePermission);

        if (!exposure.HasLimit)
            return new CreditCheckDto(exposure, amount, projected, CreditCheckVerdict.NoLimit, canOverride);

        if (projected <= exposure.CreditLimit || amount <= 0)
            return new CreditCheckDto(exposure, amount, projected, CreditCheckVerdict.WithinLimit, canOverride);

        if (exposure.EffectiveAction == CreditLimitAction.Warn)
            return new CreditCheckDto(exposure, amount, projected, CreditCheckVerdict.Warn, canOverride);

        var approvals = documentId is { } id
            ? await dbContext.CreditLimitApprovals.AsNoTracking()
                .Where(a => a.DocumentType == documentType && a.DocumentId == id)
                .ToListAsync(cancellationToken)
            : [];

        var verdict = approvals.Any(a => a.Covers(amount)) ? CreditCheckVerdict.Covered
            : exposure.EffectiveAction == CreditLimitAction.Block ? CreditCheckVerdict.Blocked
            : approvals.Any(a => a.Status == CreditLimitApprovalStatus.Pending) ? CreditCheckVerdict.ApprovalPending
            : CreditCheckVerdict.ApprovalRequired;

        return new CreditCheckDto(exposure, amount, projected, verdict, canOverride);
    }

    /// <summary>
    /// Lets the document through or says why not. <paramref name="overrideLimit"/> is the caller asking to use
    /// the override permission; when it is used, an <see cref="CreditLimitApprovalStatus.Overridden"/> record is
    /// added to the context for the caller's own save, so the breach and who allowed it are always on file.
    /// </summary>
    public async Task<Result> EnforceAsync(
        Guid customerId, CreditDocumentType documentType, Guid documentId, string documentNumber, decimal amount,
        bool overrideLimit, string errorPrefix, CancellationToken cancellationToken)
    {
        var check = await CheckAsync(customerId, documentType, documentId, amount, cancellationToken);

        if (check is null)
            return Result.Failure(Error.NotFound($"{errorPrefix}.CustomerNotFound", $"Customer '{customerId}' was not found."));

        if (check.Verdict is CreditCheckVerdict.Warn)
        {
            // The document goes through, but the breach is kept on file with the same detail an override carries.
            dbContext.CreditLimitApprovals.Add(CreditLimitApproval.Warned(
                documentType, documentId, documentNumber, customerId, amount, check.Exposure.Exposure, check.Exposure.CreditLimit,
                currentUser.UserId, clock.UtcNow));

            return Result.Success();
        }

        if (check.Verdict is CreditCheckVerdict.NoLimit or CreditCheckVerdict.WithinLimit or CreditCheckVerdict.Covered)
            return Result.Success();

        var exposure = check.Exposure;

        if (overrideLimit)
        {
            if (!check.CanOverride)
                return Result.Failure(Error.Forbidden(
                    $"{errorPrefix}.CreditOverrideForbidden", "You do not hold the permission to override a customer's credit limit."));

            dbContext.CreditLimitApprovals.Add(CreditLimitApproval.Override(
                documentType, documentId, documentNumber, customerId, amount, exposure.Exposure, exposure.CreditLimit,
                currentUser.UserId, clock.UtcNow));

            return Result.Success();
        }

        var breach = $"{documentNumber} would bring {exposure.CustomerName}'s credit exposure to {check.ProjectedExposure:N2}, " +
            $"over their credit limit of {exposure.CreditLimit:N2}.";

        return check.Verdict switch
        {
            CreditCheckVerdict.ApprovalPending => Result.Failure(Error.Validation(
                $"{errorPrefix}.CreditApprovalPending", $"{breach} Its credit approval is still waiting on the approval workflow.")),
            CreditCheckVerdict.ApprovalRequired => Result.Failure(Error.Validation(
                $"{errorPrefix}.CreditApprovalRequired", $"{breach} Request a credit approval before continuing.")),
            _ => Result.Failure(Error.Validation($"{errorPrefix}.CreditLimitExceeded", breach)),
        };
    }
}
