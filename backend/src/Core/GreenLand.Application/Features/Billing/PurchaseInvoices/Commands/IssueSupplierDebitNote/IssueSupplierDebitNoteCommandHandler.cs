using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.IssueSupplierDebitNote;

public sealed class IssueSupplierDebitNoteCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<IssueSupplierDebitNoteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(IssueSupplierDebitNoteCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PurchaseInvoices
            .FirstOrDefaultAsync(i => i.Id == request.PurchaseInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierDebitNote.NotFound", $"Purchase invoice '{request.PurchaseInvoiceId}' was not found."));

        if (invoice.Status is not (PurchaseInvoiceStatus.Posted or PurchaseInvoiceStatus.PartiallyPaid))
            return Result.Failure<Guid>(Error.Validation(
                "SupplierDebitNote.InvoiceNotPosted", $"Cannot issue a debit note against invoice '{invoice.Number}' in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

        if (request.Amount > invoice.Balance)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierDebitNote.ExceedsBalance", $"Debit note of {request.Amount} would exceed invoice '{invoice.Number}''s remaining balance of {invoice.Balance}."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("SupplierDebitNote.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierDebitNote.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.EntryDate,
            request.Description ?? $"Debit note against invoice {invoice.Number}",
            sourceType: "SupplierDebitNote",
            sourceId: invoice.Id);

        SupplierDebitNote debitNote;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(invoice.PayableAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m));
            journalEntry.AddLine(JournalEntryLine.Create(invoice.ExpenseAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            invoice.ApplyDebitNote(request.Amount);

            debitNote = SupplierDebitNote.Create(
                id => $"DN-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice.SupplierId, invoice.Id, request.FiscalPeriodId, request.EntryDate, journalEntry.Id, request.Amount, request.Description);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierDebitNote.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierDebitNote.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<SupplierDebitNote>().AddAsync(debitNote, cancellationToken);
        unitOfWork.Repository<PurchaseInvoice>().Update(invoice);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(debitNote.Id);
    }
}
