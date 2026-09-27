using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelCustomerCreditNote;

/// <summary>Mirrors <c>CancelCustomerPaymentCommandHandler</c>: builds and immediately posts a
/// reversing Journal Entry (debit/credit swapped), then rolls back the target invoice's
/// <see cref="SalesInvoice.AmountCredited"/> -- the one thing a plain journal-entry-level reversal
/// can't do on its own, since it has no idea an invoice exists.</summary>
public sealed class CancelCustomerCreditNoteCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CancelCustomerCreditNoteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CancelCustomerCreditNoteCommand request, CancellationToken cancellationToken)
    {
        var creditNote = await dbContext.CustomerCreditNotes
            .FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (creditNote is null)
            return Result.Failure<Guid>(Error.NotFound("CustomerCreditNote.NotFound", $"Customer credit note '{request.Id}' was not found."));

        if (creditNote.Status != CustomerCreditNoteStatus.Posted)
            return Result.Failure<Guid>(Error.Validation("CustomerCreditNote.AlreadyCancelled", $"Credit note '{creditNote.Number}' is already {creditNote.Status}."));

        var originalEntry = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == creditNote.JournalEntryId, cancellationToken);

        if (originalEntry is null)
            return Result.Failure<Guid>(Error.Validation("CustomerCreditNote.MissingJournalEntry", $"Credit note '{creditNote.Number}' has no journal entry to reverse."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCreditNote.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var invoice = await dbContext.SalesInvoices
            .FirstOrDefaultAsync(i => i.Id == creditNote.SalesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.Validation("CustomerCreditNote.InvoiceMissing", "The credit note's target invoice could not be found."));

        JournalEntry reversal;

        try
        {
            reversal = JournalEntry.CreateReversal(
                originalEntry,
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FiscalPeriodId,
                request.EntryDate,
                request.Description ?? $"Reversal of credit note {creditNote.Number}");

            reversal.SubmitForApproval();
            reversal.Approve();
            reversal.Post(dateTimeProvider.UtcNow);

            originalEntry.MarkReversed(reversal.Id);
            invoice.UndoCreditNote(creditNote.Amount, creditNote.BaseAmount);
            creditNote.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerCreditNote.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(reversal, cancellationToken);
        unitOfWork.Repository<JournalEntry>().Update(originalEntry);
        unitOfWork.Repository<SalesInvoice>().Update(invoice);
        unitOfWork.Repository<CustomerCreditNote>().Update(creditNote);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reversal.Id);
    }
}
