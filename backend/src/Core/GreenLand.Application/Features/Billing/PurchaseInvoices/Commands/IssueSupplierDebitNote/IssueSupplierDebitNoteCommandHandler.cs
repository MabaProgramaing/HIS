using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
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

        var currency = await DocumentCurrencies.ForDocumentAsync(
            dbContext, invoice.CurrencyCode, invoice.ExchangeRate, invoice.ExchangeRateDate, invoice.ExchangeRateSource, invoice.InvoiceDate,
            cancellationToken);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var money = currency.Value;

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

        var rounding = money.Rounding;
        // The note that credits the last of the invoice takes back whatever tax is still open.
        var share = invoice.AmountCredited + request.Amount >= invoice.Amount ? 1m : request.Amount / invoice.Amount;
        var open = invoice.JournalEntryId is { } invoiceEntryId
            ? await TaxReversal.LoadOpenAsync(dbContext, invoiceEntryId, cancellationToken)
            : [];

        var taxReversals = TaxReversal.Reverse(
            open.Select(o => new TaxReversalPortion(o, share)), rounding.Tax, request.EntryDate, request.FiscalPeriodId, journalEntry.Id,
            $"Debit note against {invoice.Number}");

        var taxAlreadyTakenBack = await dbContext.SupplierDebitNotes.AsNoTracking()
            .Where(n => n.PurchaseInvoiceId == invoice.Id && n.Status == SupplierDebitNoteStatus.Posted)
            .SumAsync(n => n.TaxAmount, cancellationToken);

        var amounts = NoteAmounts.Compute(
            money, request.Amount, share, invoice.TaxTotal, taxAlreadyTakenBack, invoice.BaseShareOf(request.Amount, money.RoundBase), taxReversals,
            invoice.Lines.GroupBy(l => l.ExpenseAccountId).Select(g => (g.Key, g.Sum(l => l.NetAmount))).ToList(), invoice.ExpenseAccountId);

        SupplierDebitNote debitNote;

        try
        {
            var (code, rate) = (money.Currency.Code, money.Currency.Rate);

            journalEntry.AddLine(JournalEntryLine.Create(invoice.PayableAccountId, request.Amount, 0m, code, rate, amounts.BaseShare, 0m, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            foreach (var (accountId, amount, baseAmount) in amounts.Accounts.Where(r => r.Amount != 0))
                journalEntry.AddLine(JournalEntryLine.Create(accountId, 0m, amount, code, rate, 0m, baseAmount, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            foreach (var (taxAccountId, amount, baseAmount) in amounts.TaxAccounts)
                journalEntry.AddLine(JournalEntryLine.Create(taxAccountId, 0m, amount, code, rate, 0m, baseAmount, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            invoice.ApplyDebitNote(request.Amount, amounts.BaseShare);

            debitNote = SupplierDebitNote.Create(
                id => $"DN-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice.SupplierId, invoice.Id, request.FiscalPeriodId, request.EntryDate, journalEntry.Id, request.Amount, request.Description, amounts.Tax, amounts.BaseShare);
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
