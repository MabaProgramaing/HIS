using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;

/// <summary>The AP mirror of RecordCustomerPaymentCommandHandler: one Cr Cash line for the total,
/// one Dr Payable line per allocated invoice.</summary>
public sealed class RecordSupplierPaymentCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordSupplierPaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordSupplierPaymentCommand request, CancellationToken cancellationToken)
    {
        var supplier = await dbContext.BillingSuppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SupplierId, cancellationToken);

        if (supplier is null)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidSupplier", "The specified supplier does not exist."));

        if (!supplier.IsActive)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InactiveSupplier", "The specified supplier is deactivated."));

        if (supplier.ProcurementStatus != SupplierProcurementStatus.Approved)
        {
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.SupplierNotApproved",
                $"Supplier '{supplier.Code}' is {supplier.ProcurementStatus}: {supplier.ProcurementStatusReason}"));
        }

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
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var invoiceIds = request.Allocations.Select(a => a.PurchaseInvoiceId).ToList();
        var invoices = await dbContext.PurchaseInvoices.Where(i => invoiceIds.Contains(i.Id)).ToListAsync(cancellationToken);

        if (invoices.Count != invoiceIds.Count)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidInvoice", "One or more specified invoices do not exist."));

        var invoicesById = invoices.ToDictionary(i => i.Id);

        foreach (var allocation in request.Allocations)
        {
            var invoice = invoicesById[allocation.PurchaseInvoiceId];

            if (invoice.SupplierId != request.SupplierId)
                return Result.Failure<Guid>(Error.Validation(
                    "SupplierPayment.InvoiceSupplierMismatch", $"Invoice '{invoice.Number}' does not belong to the specified supplier."));

            if (invoice.Status is not (PurchaseInvoiceStatus.Posted or PurchaseInvoiceStatus.PartiallyPaid))
                return Result.Failure<Guid>(Error.Validation(
                    "SupplierPayment.InvoiceNotPosted", $"Cannot record a payment against invoice '{invoice.Number}' in {invoice.Status} status -- it must be Posted or PartiallyPaid."));

            if (allocation.Amount > invoice.Balance)
                return Result.Failure<Guid>(Error.Validation(
                    "SupplierPayment.ExceedsBalance", $"Payment of {allocation.Amount} against invoice '{invoice.Number}' would exceed its remaining balance of {invoice.Balance}."));
        }

        var totalAmount = request.Allocations.Sum(a => a.Amount);

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.PaymentDate,
            request.Allocations.Count == 1
                ? $"Payment made for invoice {invoicesById[request.Allocations[0].PurchaseInvoiceId].Number}"
                : $"Payment made across {request.Allocations.Count} invoices",
            sourceType: "SupplierPayment",
            sourceId: request.Allocations.Count == 1 ? request.Allocations[0].PurchaseInvoiceId : null);

        // The same external reference cannot be recorded twice for the same supplier (spec §102 duplicate payment).
        // Only a live payment counts: a cancelled one was undone, so its reference is free to reuse.
        if (GreenLand.Domain.Common.ExternalReferenceKey.Normalize(request.PaymentReference) is { } referenceKey)
        {
            var existing = await dbContext.SupplierPayments.AsNoTracking()
                .Where(p => p.SupplierId == request.SupplierId && p.PaymentReferenceKey == referenceKey && p.Status != SupplierPaymentStatus.Cancelled)
                .Select(p => p.Number)
                .FirstOrDefaultAsync(cancellationToken);

            if (existing is not null)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "SupplierPayment.DuplicatePaymentReference",
                    $"Reference '{request.PaymentReference!.Trim()}' is already recorded as {existing}."));
            }
        }

        SupplierPayment payment;

        try
        {
            foreach (var allocation in request.Allocations)
            {
                var invoice = invoicesById[allocation.PurchaseInvoiceId];
                journalEntry.AddLine(JournalEntryLine.Create(
                    invoice.PayableAccountId, allocation.Amount, 0m, baseCurrency.Code, 1m, allocation.Amount, 0m));
            }

            journalEntry.AddLine(JournalEntryLine.Create(request.CashAccountId, 0m, totalAmount, baseCurrency.Code, 1m, 0m, totalAmount));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            payment = SupplierPayment.Create(
                id => $"PMT-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.SupplierId, request.FiscalPeriodId, request.PaymentDate,
                request.CashAccountId, journalEntry.Id, request.Description, paymentReference: request.PaymentReference);

            foreach (var allocation in request.Allocations)
            {
                payment.AddAllocation(allocation.PurchaseInvoiceId, allocation.Amount);
                invoicesById[allocation.PurchaseInvoiceId].ApplyPayment(allocation.Amount);
            }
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

        foreach (var invoice in invoices)
            unitOfWork.Repository<PurchaseInvoice>().Update(invoice);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(payment.Id);
    }
}
