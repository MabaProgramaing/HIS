using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;

/// <summary>Builds and posts a single Journal Entry (Dr Cash for the total, one Cr Receivable line
/// per allocated invoice) and applies each allocation to its invoice (Posted/PartiallyPaid ->
/// PartiallyPaid/Paid) in one call. The entry's SourceId only references a single invoice when
/// there's exactly one allocation -- with several allocations there's no single invoice left to
/// point at, so it's left null rather than picking one arbitrarily and implying it's the only one.</summary>
public sealed class RecordCustomerPaymentCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordCustomerPaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordCustomerPaymentCommand request, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);

        if (customer is null)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InvalidCustomer", "The specified customer does not exist."));

        if (!customer.IsActive)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InactiveCustomer", "The specified customer is deactivated."));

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

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "CustomerPayment.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var invoiceIds = request.Allocations.Select(a => a.SalesInvoiceId).ToList();
        var invoices = await dbContext.SalesInvoices.Where(i => invoiceIds.Contains(i.Id)).ToListAsync(cancellationToken);

        if (invoices.Count != invoiceIds.Count)
            return Result.Failure<Guid>(Error.Validation("CustomerPayment.InvalidInvoice", "One or more specified invoices do not exist."));

        var invoicesById = invoices.ToDictionary(i => i.Id);

        foreach (var allocation in request.Allocations)
        {
            var invoice = invoicesById[allocation.SalesInvoiceId];

            if (invoice.CustomerId != request.CustomerId)
                return Result.Failure<Guid>(Error.Validation(
                    "CustomerPayment.InvoiceCustomerMismatch", $"Invoice '{invoice.Number}' does not belong to the specified customer."));

            if (invoice.Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
                return Result.Failure<Guid>(Error.Validation(
                    "CustomerPayment.InvoiceNotPosted", $"Cannot record a payment against invoice '{invoice.Number}' in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

            if (allocation.Amount > invoice.Balance)
                return Result.Failure<Guid>(Error.Validation(
                    "CustomerPayment.ExceedsBalance", $"Payment of {allocation.Amount} against invoice '{invoice.Number}' would exceed its remaining balance of {invoice.Balance}."));
        }

        var totalAmount = request.Allocations.Sum(a => a.Amount);

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.PaymentDate,
            request.Allocations.Count == 1
                ? $"Payment received for invoice {invoicesById[request.Allocations[0].SalesInvoiceId].Number}"
                : $"Payment received across {request.Allocations.Count} invoices",
            sourceType: "CustomerPayment",
            sourceId: request.Allocations.Count == 1 ? request.Allocations[0].SalesInvoiceId : null);

        // The same external reference cannot be recorded twice for the same customer (spec §102 duplicate payment).
        // Only a live payment counts: a cancelled one was undone, so its reference is free to reuse.
        if (GreenLand.Domain.Common.ExternalReferenceKey.Normalize(request.PaymentReference) is { } referenceKey)
        {
            var existing = await dbContext.CustomerPayments.AsNoTracking()
                .Where(p => p.CustomerId == request.CustomerId && p.PaymentReferenceKey == referenceKey && p.Status != CustomerPaymentStatus.Cancelled)
                .Select(p => p.Number)
                .FirstOrDefaultAsync(cancellationToken);

            if (existing is not null)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "CustomerPayment.DuplicatePaymentReference",
                    $"Reference '{request.PaymentReference!.Trim()}' is already recorded as {existing}."));
            }
        }

        CustomerPayment payment;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(request.CashAccountId, totalAmount, 0m, baseCurrency.Code, 1m, totalAmount, 0m));

            foreach (var allocation in request.Allocations)
            {
                var invoice = invoicesById[allocation.SalesInvoiceId];
                journalEntry.AddLine(JournalEntryLine.Create(
                    invoice.ReceivableAccountId, 0m, allocation.Amount, baseCurrency.Code, 1m, 0m, allocation.Amount));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment = CustomerPayment.Create(
                id => $"RCPT-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.CustomerId, request.FiscalPeriodId, request.PaymentDate,
                request.CashAccountId, journalEntry.Id, request.Description, paymentReference: request.PaymentReference);

            foreach (var allocation in request.Allocations)
            {
                payment.AddAllocation(allocation.SalesInvoiceId, allocation.Amount);
                invoicesById[allocation.SalesInvoiceId].ApplyPayment(allocation.Amount);
            }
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

        foreach (var invoice in invoices)
            unitOfWork.Repository<SalesInvoice>().Update(invoice);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(payment.Id);
    }
}
