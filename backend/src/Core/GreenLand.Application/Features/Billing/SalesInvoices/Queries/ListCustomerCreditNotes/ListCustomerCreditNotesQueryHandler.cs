using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesInvoices.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListCustomerCreditNotes;

public sealed class ListCustomerCreditNotesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCustomerCreditNotesQuery, Result<IReadOnlyList<CustomerCreditNoteDto>>>
{
    public async Task<Result<IReadOnlyList<CustomerCreditNoteDto>>> Handle(ListCustomerCreditNotesQuery request, CancellationToken cancellationToken)
    {
        var creditNotes = await dbContext.CustomerCreditNotes.AsNoTracking()
            .Where(n => n.SalesInvoiceId == request.SalesInvoiceId)
            .OrderByDescending(n => n.CreditNoteDate)
            .ThenByDescending(n => n.Number)
            .Select(n => new CustomerCreditNoteDto(
                n.Id, n.Number, n.SalesInvoiceId, n.CustomerId, n.CreditNoteDate, n.Description, n.Amount, n.Status, n.JournalEntryId, n.TaxAmount))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CustomerCreditNoteDto>>(creditNotes);
    }
}
