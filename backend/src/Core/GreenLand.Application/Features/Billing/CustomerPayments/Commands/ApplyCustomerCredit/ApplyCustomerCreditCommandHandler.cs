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

        // Advances are held in the base currency (see CustomerPayment.Create); drawing one down against a foreign-currency
        // invoice would need its own conversion and exchange difference, which this path does not post.
        if (invoice.IsForeignCurrency)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerCredit.ForeignCurrencyInvoice", $"Invoice '{invoice.Number}' is in {invoice.CurrencyCode}; an advance held in the base currency cannot be applied to it -- record a payment in {invoice.CurrencyCode} instead."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("CustomerCredit.NoBaseCurrency", "No base currency is configured yet."));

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
            journalEntry.AddLine(JournalEntryLine.Create(payment.AdvanceAccountId.Value, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m, companyId: payment.CompanyId, branchId: payment.BranchId));
            journalEntry.AddLine(JournalEntryLine.Create(invoice.ReceivableAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount, companyId: payment.CompanyId, branchId: payment.BranchId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment.ApplyCredit(invoice.Id, request.Amount);
            invoice.ApplyPayment(request.Amount);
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
