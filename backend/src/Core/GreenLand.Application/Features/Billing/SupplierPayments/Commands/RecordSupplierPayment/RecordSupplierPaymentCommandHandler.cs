using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;

/// <summary>The AP mirror of <c>RecordCustomerPaymentCommandHandler</c>: Dr Payable, Cr Cash
/// (flipped from AR's Dr Cash, Cr Receivable).</summary>
public sealed class RecordSupplierPaymentCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordSupplierPaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordSupplierPaymentCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PurchaseInvoices.FirstOrDefaultAsync(i => i.Id == request.PurchaseInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierPayment.InvalidInvoice", $"Purchase invoice '{request.PurchaseInvoiceId}' was not found."));

        if (invoice.Status is not (PurchaseInvoiceStatus.Posted or PurchaseInvoiceStatus.PartiallyPaid))
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.InvoiceNotPosted", $"Cannot record a payment against an invoice in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

        if (request.Amount > invoice.Balance)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.ExceedsBalance", $"Payment of {request.Amount} would exceed the invoice's remaining balance of {invoice.Balance}."));

        var cashAccount = await dbContext.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.CashAccountId, cancellationToken);

        if (cashAccount is null)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidCashAccount", "The specified cash account does not exist."));

        if (!cashAccount.IsPostingAccount || !cashAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.InvalidCashAccount", $"Account '{cashAccount.Code}' must be an active posting account."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == invoice.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            invoice.FiscalPeriodId,
            request.PaymentDate,
            $"Payment made for invoice {invoice.Number}",
            sourceType: "SupplierPayment",
            sourceId: invoice.Id);

        SupplierPayment payment;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(invoice.PayableAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m));
            journalEntry.AddLine(JournalEntryLine.Create(request.CashAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment = SupplierPayment.Create(
                id => $"PMT-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice.SupplierId, invoice.Id, invoice.FiscalPeriodId, request.PaymentDate,
                request.CashAccountId, request.Amount, journalEntry.Id, request.Description);

            invoice.ApplyPayment(request.Amount);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<SupplierPayment>().AddAsync(payment, cancellationToken);
        unitOfWork.Repository<PurchaseInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(payment.Id);
    }
}
