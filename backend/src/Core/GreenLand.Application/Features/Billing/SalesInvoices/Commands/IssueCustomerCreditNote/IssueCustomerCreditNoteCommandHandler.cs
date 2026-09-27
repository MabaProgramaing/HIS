using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Tax;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;

/// <summary>A credit note takes back its proportional share (amount / invoice total) of everything the invoice
/// posted (spec §11, §81): revenue per revenue account and tax per tax transaction, so the output tax the
/// return declares falls with the customer's balance. Partial notes each take their own share, capped at what is
/// still open. A note on a foreign-currency invoice is in the invoice's currency and converts at the invoice's own rate,
/// so it reverses exactly what the invoice booked and no exchange difference arises (see <see cref="NoteAmounts"/>).</summary>
public sealed class IssueCustomerCreditNoteCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<IssueCustomerCreditNoteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(IssueCustomerCreditNoteCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.SalesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.NotFound("CustomerCreditNote.NotFound", $"Sales invoice '{request.SalesInvoiceId}' was not found."));

        if (invoice.Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCreditNote.InvoiceNotPosted", $"Cannot issue a credit note against invoice '{invoice.Number}' in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

        if (request.Amount > invoice.Balance)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCreditNote.ExceedsBalance", $"Credit note of {request.Amount} would exceed invoice '{invoice.Number}''s remaining balance of {invoice.Balance}."));

        var currency = await DocumentCurrencies.ForDocumentAsync(
            dbContext, invoice.CurrencyCode, invoice.ExchangeRate, invoice.ExchangeRateDate, invoice.ExchangeRateSource, invoice.InvoiceDate,
            cancellationToken);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var money = currency.Value;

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

        var rounding = money.Rounding;
        // The note that credits the last of the invoice takes back whatever tax is still open.
        var share = invoice.AmountCredited + request.Amount >= invoice.Amount ? 1m : request.Amount / invoice.Amount;
        var open = invoice.JournalEntryId is { } invoiceEntryId
            ? await TaxReversal.LoadOpenAsync(dbContext, invoiceEntryId, cancellationToken)
            : [];

        var taxReversals = TaxReversal.Reverse(
            open.Select(o => new TaxReversalPortion(o, share)), rounding.Tax, request.EntryDate, request.FiscalPeriodId, journalEntry.Id,
            $"Credit note against {invoice.Number}");

        var taxAlreadyTakenBack = await dbContext.CustomerCreditNotes.AsNoTracking()
            .Where(n => n.SalesInvoiceId == invoice.Id && n.Status == CustomerCreditNoteStatus.Posted)
            .SumAsync(n => n.TaxAmount, cancellationToken);

        var amounts = NoteAmounts.Compute(
            money, request.Amount, share, invoice.TaxTotal, taxAlreadyTakenBack, invoice.BaseShareOf(request.Amount, money.RoundBase), taxReversals,
            invoice.Lines.GroupBy(l => l.RevenueAccountId).Select(g => (g.Key, g.Sum(l => l.NetAmount))).ToList(), invoice.RevenueAccountId);

        CustomerCreditNote creditNote;
        var discountAccountId = await SalesDiscountPosting.AccountAsync(dbContext, cancellationToken);

        try
        {
            var (code, rate) = (money.Currency.Code, money.Currency.Rate);
            var (revenue, discount, discountBase) = SalesDiscountPosting.GrossUp(
                amounts.Accounts, SalesDiscountPosting.Ratios(invoice.Lines), discountAccountId, money.Rounding.Line, money.BaseRounding);

            foreach (var (accountId, amount, baseAmount) in revenue.Where(r => r.Amount != 0))
                journalEntry.AddLine(JournalEntryLine.Create(accountId, amount, 0m, code, rate, baseAmount, 0m, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            if (discount != 0)
                journalEntry.AddLine(JournalEntryLine.Create(discountAccountId!.Value, 0m, discount, code, rate, 0m, discountBase, "Sales discount", companyId: invoice.CompanyId, branchId: invoice.BranchId));

            foreach (var (taxAccountId, amount, baseAmount) in amounts.TaxAccounts)
                journalEntry.AddLine(JournalEntryLine.Create(taxAccountId, amount, 0m, code, rate, baseAmount, 0m, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            journalEntry.AddLine(JournalEntryLine.Create(invoice.ReceivableAccountId, 0m, request.Amount, code, rate, 0m, amounts.BaseShare, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            invoice.ApplyCreditNote(request.Amount, amounts.BaseShare);

            creditNote = CustomerCreditNote.Create(
                id => $"CN-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice.CustomerId, invoice.Id, request.FiscalPeriodId, request.EntryDate, journalEntry.Id, request.Amount, request.Description, amounts.Tax, amounts.BaseShare);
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

        foreach (var reversal in taxReversals)
            await unitOfWork.Repository<TaxTransaction>().AddAsync(reversal, cancellationToken);

        unitOfWork.Repository<SalesInvoice>().Update(invoice);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(creditNote.Id);
    }
}
