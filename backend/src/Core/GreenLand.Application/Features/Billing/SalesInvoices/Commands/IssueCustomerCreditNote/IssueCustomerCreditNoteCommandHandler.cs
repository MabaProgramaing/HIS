using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;

public sealed class IssueCustomerCreditNoteCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<IssueCustomerCreditNoteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(IssueCustomerCreditNoteCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices
            .FirstOrDefaultAsync(i => i.Id == request.SalesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.NotFound("CustomerCreditNote.NotFound", $"Sales invoice '{request.SalesInvoiceId}' was not found."));

        if (invoice.Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCreditNote.InvoiceNotPosted", $"Cannot issue a credit note against invoice '{invoice.Number}' in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

        if (request.Amount > invoice.Balance)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCreditNote.ExceedsBalance", $"Credit note of {request.Amount} would exceed invoice '{invoice.Number}''s remaining balance of {invoice.Balance}."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("CustomerCreditNote.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCreditNote.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.EntryDate,
            request.Description ?? $"Credit note against invoice {invoice.Number}",
            sourceType: "CustomerCreditNote",
            sourceId: invoice.Id);

        CustomerCreditNote creditNote;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(invoice.RevenueAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m));
            journalEntry.AddLine(JournalEntryLine.Create(invoice.ReceivableAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            invoice.ApplyCreditNote(request.Amount);

            creditNote = CustomerCreditNote.Create(
                id => $"CN-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice.CustomerId, invoice.Id, request.FiscalPeriodId, request.EntryDate, journalEntry.Id, request.Amount, request.Description);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerCreditNote.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerCreditNote.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<CustomerCreditNote>().AddAsync(creditNote, cancellationToken);
        unitOfWork.Repository<SalesInvoice>().Update(invoice);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(creditNote.Id);
    }
}
