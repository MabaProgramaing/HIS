using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CancelSupplierDebitNote;

/// <summary>Mirrors <c>CancelCustomerCreditNoteCommandHandler</c> for the AP side.</summary>
public sealed class CancelSupplierDebitNoteCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CancelSupplierDebitNoteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CancelSupplierDebitNoteCommand request, CancellationToken cancellationToken)
    {
        var debitNote = await dbContext.SupplierDebitNotes
            .FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (debitNote is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierDebitNote.NotFound", $"Supplier debit note '{request.Id}' was not found."));

        if (debitNote.Status != SupplierDebitNoteStatus.Posted)
            return Result.Failure<Guid>(Error.Validation("SupplierDebitNote.AlreadyCancelled", $"Debit note '{debitNote.Number}' is already {debitNote.Status}."));

        var originalEntry = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == debitNote.JournalEntryId, cancellationToken);

        if (originalEntry is null)
            return Result.Failure<Guid>(Error.Validation("SupplierDebitNote.MissingJournalEntry", $"Debit note '{debitNote.Number}' has no journal entry to reverse."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierDebitNote.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var invoice = await dbContext.PurchaseInvoices
            .FirstOrDefaultAsync(i => i.Id == debitNote.PurchaseInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.Validation("SupplierDebitNote.InvoiceMissing", "The debit note's target invoice could not be found."));

        JournalEntry reversal;

        try
        {
            reversal = JournalEntry.CreateReversal(
                originalEntry,
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FiscalPeriodId,
                request.EntryDate,
                request.Description ?? $"Reversal of debit note {debitNote.Number}");

            reversal.SubmitForApproval();
            reversal.Approve();
            reversal.Post(dateTimeProvider.UtcNow);

            originalEntry.MarkReversed(reversal.Id);
            invoice.UndoDebitNote(debitNote.Amount, debitNote.BaseAmount);
            debitNote.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierDebitNote.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(reversal, cancellationToken);
        unitOfWork.Repository<JournalEntry>().Update(originalEntry);
        unitOfWork.Repository<PurchaseInvoice>().Update(invoice);
        unitOfWork.Repository<SupplierDebitNote>().Update(debitNote);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reversal.Id);
    }
}
