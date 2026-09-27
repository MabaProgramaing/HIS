using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomerPayments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Queries.ListCustomerPayments;

/// <summary>Projects to the DTO in memory, after the query materializes, rather than inside the EF
/// query -- with a nested Allocations collection that itself needs a lookup (invoice number) that
/// has no configured navigation to join through, building the DTO in LINQ-to-Objects sidesteps the
/// whole class of EF-translation bug ListSalesInvoicesQueryHandler shipped with (ordering after a
/// DTO projection); there's no query left for EF to mistranslate once materialization has already
/// happened.</summary>
public sealed class ListCustomerPaymentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCustomerPaymentsQuery, Result<IReadOnlyList<CustomerPaymentDto>>>
{
    public async Task<Result<IReadOnlyList<CustomerPaymentDto>>> Handle(ListCustomerPaymentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CustomerPayments.AsNoTracking().Include(p => p.Allocations).Include(p => p.CreditApplications).Include(p => p.Refunds).AsQueryable();

        if (request.CustomerId is { } customerId)
            query = query.Where(p => p.CustomerId == customerId);

        if (request.BranchId is { } branchId)
            query = query.Where(p => p.BranchId == branchId);

        if (request.CompanyId is { } companyId)
            query = query.Where(p => p.CompanyId == companyId);

        var payments = await query
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Number)
            .ToListAsync(cancellationToken);

        var customerIds = payments.Select(p => p.CustomerId).Distinct().ToList();
        var customersById = await dbContext.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => (c.Code, c.Name), cancellationToken);

        var invoiceIds = payments.SelectMany(p => p.Allocations).Select(a => a.SalesInvoiceId).Distinct().ToList();
        var invoiceNumbersById = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => invoiceIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Number, cancellationToken);

        var dtos = payments.Select(p => new CustomerPaymentDto(
            p.Id, p.Number, p.CustomerId, customersById[p.CustomerId].Code, customersById[p.CustomerId].Name, p.FiscalPeriodId,
            p.PaymentDate, p.Description, p.CashAccountId, p.Amount, p.UnappliedAmount, p.RemainingCredit, p.JournalEntryId, p.Status.ToString(),
            p.Allocations.Select(a => new CustomerPaymentAllocationDto(a.SalesInvoiceId, invoiceNumbersById[a.SalesInvoiceId], a.Amount)).ToList(),
            p.PaymentReference, p.CurrencyCode, p.ExchangeRate, p.RealizedExchangeDifference, p.CompanyId, p.BranchId))
            .ToList();

        return Result.Success<IReadOnlyList<CustomerPaymentDto>>(dtos);
    }
}
