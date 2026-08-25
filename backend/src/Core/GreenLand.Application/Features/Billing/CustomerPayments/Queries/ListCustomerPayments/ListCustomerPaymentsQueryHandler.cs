using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomerPayments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Queries.ListCustomerPayments;

public sealed class ListCustomerPaymentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCustomerPaymentsQuery, Result<IReadOnlyList<CustomerPaymentDto>>>
{
    public async Task<Result<IReadOnlyList<CustomerPaymentDto>>> Handle(ListCustomerPaymentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CustomerPayments.AsNoTracking();

        if (request.CustomerId is { } customerId)
            query = query.Where(p => p.CustomerId == customerId);

        // Order before projecting to the DTO -- see ListSalesInvoicesQueryHandler for why: EF can't
        // translate an OrderBy over a member of a record just constructed in the same query.
        var payments = await query
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Number)
            .Join(dbContext.Customers.AsNoTracking(), p => p.CustomerId, c => c.Id, (p, c) => new { Payment = p, c.Code, c.Name })
            .Join(dbContext.SalesInvoices.AsNoTracking(), x => x.Payment.SalesInvoiceId, i => i.Id, (x, i) => new CustomerPaymentDto(
                x.Payment.Id, x.Payment.Number, x.Payment.CustomerId, x.Code, x.Name, x.Payment.SalesInvoiceId, i.Number,
                x.Payment.PaymentDate, x.Payment.Description, x.Payment.CashAccountId, x.Payment.Amount, x.Payment.JournalEntryId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CustomerPaymentDto>>(payments);
    }
}
