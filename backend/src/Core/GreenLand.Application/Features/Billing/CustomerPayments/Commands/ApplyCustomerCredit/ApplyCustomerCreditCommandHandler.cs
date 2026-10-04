using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit;

/// <summary>Posts a two-line Journal Entry (Dr the advance's own account, Cr the invoice's
/// receivable account) and records both sides of the draw-down: <see cref="CustomerPayment.ApplyCredit"/>
/// on the source advance and <see cref="SalesInvoice.ApplyPayment"/> on the target invoice.</summary>
public sealed class ApplyCustomerCreditCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApplyCustomerCreditCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ApplyCustomerCreditCommand request, CancellationToken cancellationToken)
    {
        var payment = await dbContext.CustomerPayments
            .Include(p => p.CreditApplications)
            .FirstOrDefaultAsync(p => p.Id == request.CustomerPaymentId, cancellationToken);

        if (payment is null)
            return Result.Failure<Guid>(Error.NotFound("CustomerCredit.NotFound", $"Customer payment '{request.CustomerPaymentId}' was not found."));

        if (payment.Status != CustomerPaymentStatus.Posted)
            return Result.Failure<Guid>(Error.Validation("CustomerCredit.PaymentNotPosted", $"Payment '{payment.Number}' is {payment.Status}, not Posted."));

        if (payment.AdvanceAccountId is null)
            return Result.Failure<Guid>(Error.Validation("CustomerCredit.NoAdvanceAccount", $"Payment '{payment.Number}' has no unapplied advance to draw against."));

        if (request.Amount > payment.RemainingCredit)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCredit.ExceedsRemainingCredit", $"Cannot apply {request.Amount} -- only {payment.RemainingCredit} of credit remains on payment '{payment.Number}'."));

        var invoice = await dbContext.SalesInvoices.FirstOrDefaultAsync(i => i.Id == request.SalesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.Validation("CustomerCredit.InvalidInvoice", "The specified invoice does not exist."));

        if (invoice.CustomerId != payment.CustomerId)
            return Result.Failure<Guid>(Error.Validation("CustomerCredit.InvoiceCustomerMismatch", $"Invoice '{invoice.Number}' does not belong to this payment's customer."));

        if (invoice.Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCredit.InvoiceNotPosted", $"Cannot apply credit to invoice '{invoice.Number}' in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

        if (request.Amount > invoice.Balance)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCredit.ExceedsBalance", $"Applying {request.Amount} to invoice '{invoice.Number}' would exceed its remaining balance of {invoice.Balance}."));

        if (invoice.CompanyId != payment.CompanyId)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCredit.CompanyMismatch", $"Invoice '{invoice.Number}' belongs to a different company than this advance -- one company's credit cannot settle another's invoice."));


        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("CustomerCredit.NoBaseCurrency", "No base currency is configured yet."));

        // An advance settles invoices in its own currency (spec §44); a different one needs a payment of its own.
        var advanceCurrency = payment.CurrencyCode ?? baseCurrency.Code;

        if ((invoice.CurrencyCode ?? baseCurrency.Code) != advanceCurrency)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCredit.CurrencyMismatch", $"Invoice '{invoice.Number}' is in {invoice.CurrencyCode ?? baseCurrency.Code} but the advance is held in {advanceCurrency}."));

        var rounding = new RoundingRule(baseCurrency.DecimalPlaces, (await Rounding.RoundingRulesLoader.LoadAsync(dbContext, cancellationToken)).CurrencyMethod);
        // The advance leaves at the rate it came in at, the invoice's receivable clears at the rate it was booked at;
        // the gap is a realized exchange difference (spec §46).
        var advanceBase = payment.CurrencyCode is null ? request.Amount : rounding.Round(request.Amount * payment.ExchangeRate);
        var invoiceBase = invoice.BaseShareOf(request.Amount, rounding.Round);
        var gain = advanceBase - invoiceBase;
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
                "CustomerCredit.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.EntryDate,
            request.Description ?? $"Credit from {payment.Number} applied to invoice {invoice.Number}",
            sourceType: "CustomerCreditApplication",
            sourceId: invoice.Id);

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(payment.AdvanceAccountId.Value, request.Amount, 0m, advanceCurrency, payment.ExchangeRate, advanceBase, 0m, companyId: payment.CompanyId, branchId: payment.BranchId));
            journalEntry.AddLine(JournalEntryLine.Create(invoice.ReceivableAccountId, 0m, request.Amount, advanceCurrency, invoice.ExchangeRate, 0m, invoiceBase, companyId: payment.CompanyId, branchId: payment.BranchId));
            DocumentCurrencies.AddExchangeDifference(journalEntry, gain, exchangeAccounts, baseCurrency.Code, payment.CompanyId, payment.BranchId);

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment.ApplyCredit(invoice.Id, request.Amount);
            invoice.ApplyPayment(request.Amount, invoiceBase);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerCredit.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerCredit.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        unitOfWork.Repository<CustomerPayment>().Update(payment);
        unitOfWork.Repository<SalesInvoice>().Update(invoice);

        // payment is an existing, already-tracked entity (unlike RecordCustomerPaymentCommandHandler,
        // where allocations are always added to a brand-new payment) -- EF's change tracker infers a
        // newly-added child of an already-tracked parent's collection as Modified, not Added, since it
        // already has a (client-generated) non-default key. Marking it explicitly avoids a spurious
        // concurrency exception when SaveChanges tries to UPDATE a row that was never inserted.
        dbContext.CustomerPaymentCreditApplications.Add(payment.CreditApplications.Last());

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
