using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.ApplySupplierCredit;

/// <summary>Mirrors <c>ApplyCustomerCreditCommandHandler</c> for the AP side, debit/credit swapped:
/// Dr the invoice's payable account (settling what's owed), Cr the advance's own prepaid-asset
/// account (drawing it down).</summary>
public sealed class ApplySupplierCreditCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApplySupplierCreditCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ApplySupplierCreditCommand request, CancellationToken cancellationToken)
    {
        var payment = await dbContext.SupplierPayments
            .Include(p => p.CreditApplications)
            .FirstOrDefaultAsync(p => p.Id == request.SupplierPaymentId, cancellationToken);

        if (payment is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierCredit.NotFound", $"Supplier payment '{request.SupplierPaymentId}' was not found."));

        if (payment.Status != SupplierPaymentStatus.Posted)
            return Result.Failure<Guid>(Error.Validation("SupplierCredit.PaymentNotPosted", $"Payment '{payment.Number}' is {payment.Status}, not Posted."));

        if (payment.AdvanceAccountId is null)
            return Result.Failure<Guid>(Error.Validation("SupplierCredit.NoAdvanceAccount", $"Payment '{payment.Number}' has no unapplied advance to draw against."));

        if (request.Amount > payment.RemainingCredit)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierCredit.ExceedsRemainingCredit", $"Cannot apply {request.Amount} -- only {payment.RemainingCredit} of credit remains on payment '{payment.Number}'."));

        var invoice = await dbContext.PurchaseInvoices.FirstOrDefaultAsync(i => i.Id == request.PurchaseInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.Validation("SupplierCredit.InvalidInvoice", "The specified invoice does not exist."));

        if (invoice.SupplierId != payment.SupplierId)
            return Result.Failure<Guid>(Error.Validation("SupplierCredit.InvoiceSupplierMismatch", $"Invoice '{invoice.Number}' does not belong to this payment's supplier."));

        if (invoice.Status is not (PurchaseInvoiceStatus.Posted or PurchaseInvoiceStatus.PartiallyPaid))
            return Result.Failure<Guid>(Error.Validation(
                "SupplierCredit.InvoiceNotPosted", $"Cannot apply credit to invoice '{invoice.Number}' in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

        if (request.Amount > invoice.Balance)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierCredit.ExceedsBalance", $"Applying {request.Amount} to invoice '{invoice.Number}' would exceed its remaining balance of {invoice.Balance}."));

        if (invoice.CompanyId != payment.CompanyId)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierCredit.CompanyMismatch", $"Invoice '{invoice.Number}' belongs to a different company than this advance -- one company's credit cannot settle another's invoice."));


        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("SupplierCredit.NoBaseCurrency", "No base currency is configured yet."));

        // An advance settles invoices in its own currency (spec §44); a different one needs a payment of its own.
        var advanceCurrency = payment.CurrencyCode ?? baseCurrency.Code;

        if ((invoice.CurrencyCode ?? baseCurrency.Code) != advanceCurrency)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierCredit.CurrencyMismatch", $"Invoice '{invoice.Number}' is in {invoice.CurrencyCode ?? baseCurrency.Code} but the advance is held in {advanceCurrency}."));

        var rounding = new RoundingRule(baseCurrency.DecimalPlaces, (await Rounding.RoundingRulesLoader.LoadAsync(dbContext, cancellationToken)).CurrencyMethod);
        // The advance leaves at the rate it came in at, the invoice's payable clears at the rate it was booked at;
        // the gap is a realized exchange difference (spec §46).
        var advanceBase = payment.CurrencyCode is null ? request.Amount : rounding.Round(request.Amount * payment.ExchangeRate);
        var invoiceBase = invoice.BaseShareOf(request.Amount, rounding.Round);
        var gain = invoiceBase - advanceBase;
        (Guid LossAccountId, Guid GainAccountId) exchangeAccounts = default;

        if (gain != 0)
        {
            var accounts = await DocumentCurrencies.ExchangeDifferenceAccountsAsync(dbContext, cancellationToken);

            if (accounts.IsFailure)
                return Result.Failure<Guid>(accounts.FirstError);

            exchangeAccounts = accounts.Value;
        }

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierCredit.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.EntryDate,
            request.Description ?? $"Credit from {payment.Number} applied to invoice {invoice.Number}",
            sourceType: "SupplierCreditApplication",
            sourceId: invoice.Id);

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(invoice.PayableAccountId, request.Amount, 0m, advanceCurrency, invoice.ExchangeRate, invoiceBase, 0m, companyId: payment.CompanyId, branchId: payment.BranchId));
            journalEntry.AddLine(JournalEntryLine.Create(payment.AdvanceAccountId.Value, 0m, request.Amount, advanceCurrency, payment.ExchangeRate, 0m, advanceBase, companyId: payment.CompanyId, branchId: payment.BranchId));
            DocumentCurrencies.AddExchangeDifference(journalEntry, gain, exchangeAccounts, baseCurrency.Code, payment.CompanyId, payment.BranchId);

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment.ApplyCredit(invoice.Id, request.Amount);
            invoice.ApplyPayment(request.Amount, invoiceBase);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierCredit.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierCredit.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        unitOfWork.Repository<SupplierPayment>().Update(payment);
        unitOfWork.Repository<PurchaseInvoice>().Update(invoice);

        // See ApplyCustomerCreditCommandHandler's identical line for why this is needed: EF infers a
        // newly-added child of an already-tracked, pre-existing parent as Modified rather than Added.
        dbContext.SupplierPaymentCreditApplications.Add(payment.CreditApplications.Last());

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
