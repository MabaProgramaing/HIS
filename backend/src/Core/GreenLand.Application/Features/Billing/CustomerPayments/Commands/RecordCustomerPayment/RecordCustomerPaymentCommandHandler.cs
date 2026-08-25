using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;

/// <summary>Builds and posts a Journal Entry (Dr Cash, Cr Receivable) for the requested amount and
/// applies it to the invoice (Posted/PartiallyPaid -> PartiallyPaid/Paid) in one call -- the AR
/// mirror of <c>PostSalesInvoiceCommandHandler</c>, except the source document here is the payment
/// itself rather than a draft invoice awaiting a separate post step. The journal entry's SourceId
/// references the invoice being paid (known upfront), not the payment record's own id (which
/// doesn't exist until after the journal entry is built) -- an invoice can now have several
/// payments applied against it (partial payments), so SourceId alone doesn't uniquely identify
/// which payment produced this entry, but it's still the most useful traceability link available.</summary>
public sealed class RecordCustomerPaymentCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordCustomerPaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordCustomerPaymentCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices.FirstOrDefaultAsync(i => i.Id == request.SalesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.NotFound("CustomerPayment.InvalidInvoice", $"Sales invoice '{request.SalesInvoiceId}' was not found."));

        if (invoice.Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
            return Result.Failure<Guid>(Error.Validation(
                "CustomerPayment.InvoiceNotPosted", $"Cannot record a payment against an invoice in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

        if (request.Amount > invoice.Balance)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerPayment.ExceedsBalance", $"Payment of {request.Amount} would exceed the invoice's remaining balance of {invoice.Balance}."));

        var cashAccount = await dbContext.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.CashAccountId, cancellationToken);

        if (cashAccount is null)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InvalidCashAccount", "The specified cash account does not exist."));

        if (!cashAccount.IsPostingAccount || !cashAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerPayment.InvalidCashAccount", $"Account '{cashAccount.Code}' must be an active posting account."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.NoBaseCurrency", "No base currency is configured yet."));

        // Posts into the invoice's own fiscal period, same simplification VoidSalesInvoiceCommandHandler
        // makes -- there's no "find the fiscal period for a date" lookup in this codebase yet, so a
        // payment recorded weeks after the invoice still posts into the invoice's period rather than
        // the period the payment actually happened in.
        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == invoice.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerPayment.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            invoice.FiscalPeriodId,
            request.PaymentDate,
            $"Payment received for invoice {invoice.Number}",
            sourceType: "CustomerPayment",
            sourceId: invoice.Id);

        CustomerPayment payment;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(request.CashAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m));
            journalEntry.AddLine(JournalEntryLine.Create(invoice.ReceivableAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment = CustomerPayment.Create(
                id => $"RCPT-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice.CustomerId, invoice.Id, invoice.FiscalPeriodId, request.PaymentDate,
                request.CashAccountId, request.Amount, journalEntry.Id, request.Description);

            invoice.ApplyPayment(request.Amount);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<CustomerPayment>().AddAsync(payment, cancellationToken);
        unitOfWork.Repository<SalesInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(payment.Id);
    }
}
