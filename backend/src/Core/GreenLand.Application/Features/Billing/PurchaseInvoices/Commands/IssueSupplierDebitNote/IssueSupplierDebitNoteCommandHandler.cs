using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Application.Features.Billing.Tax;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.IssueSupplierDebitNote;

/// <summary>The AP mirror of <c>IssueCustomerCreditNoteCommandHandler</c> (spec §14, §185): Dr Payable for the
/// note, Cr each line's expense (or GRNI) account and Cr the input tax account for the note's proportional share,
/// with input tax transactions reversed to match.</summary>
public sealed class IssueSupplierDebitNoteCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<IssueSupplierDebitNoteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(IssueSupplierDebitNoteCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PurchaseInvoices
            .Include(i => i.Lines)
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

        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        // The note that credits the last of the invoice takes back whatever tax is still open.
        var share = invoice.AmountCredited + request.Amount >= invoice.Amount ? 1m : request.Amount / invoice.Amount;
        var open = invoice.JournalEntryId is { } invoiceEntryId
            ? await TaxReversal.LoadOpenAsync(dbContext, invoiceEntryId, cancellationToken)
            : [];

        var taxReversals = TaxReversal.Reverse(
            open.Select(o => new TaxReversalPortion(o, share)), rounding.Tax, request.EntryDate, request.FiscalPeriodId, journalEntry.Id,
            $"Debit note against {invoice.Number}");

        var tax = -taxReversals.Sum(t => t.TaxAmount);
        var net = request.Amount - tax;

        var expenseSplit = TaxReversal.Split(
            net, invoice.Lines.GroupBy(l => l.ExpenseAccountId).Select(g => (g.Key, g.Sum(l => l.NetAmount))).ToList(), rounding.Line);

        if (expenseSplit.Count == 0 && net > 0)
            expenseSplit = [(invoice.ExpenseAccountId, net)];

        SupplierDebitNote debitNote;

        try
        {
            var currency = baseCurrency.Code;

            journalEntry.AddLine(JournalEntryLine.Create(invoice.PayableAccountId, request.Amount, 0m, currency, 1m, request.Amount, 0m));

            foreach (var (accountId, amount) in expenseSplit.Where(r => r.Amount != 0))
                journalEntry.AddLine(JournalEntryLine.Create(accountId, 0m, amount, currency, 1m, 0m, amount));

            foreach (var taxAccount in taxReversals.GroupBy(t => t.TaxAccountId))
            {
                var amount = -taxAccount.Sum(t => t.TaxAmount);

                if (amount != 0)
                    journalEntry.AddLine(JournalEntryLine.Create(taxAccount.Key, 0m, amount, currency, 1m, 0m, amount));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            invoice.ApplyDebitNote(request.Amount);

            debitNote = SupplierDebitNote.Create(
                id => $"DN-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice.SupplierId, invoice.Id, request.FiscalPeriodId, request.EntryDate, journalEntry.Id, request.Amount, request.Description, tax);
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

        foreach (var reversal in taxReversals)
            await unitOfWork.Repository<TaxTransaction>().AddAsync(reversal, cancellationToken);

        unitOfWork.Repository<PurchaseInvoice>().Update(invoice);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(debitNote.Id);
    }
}
