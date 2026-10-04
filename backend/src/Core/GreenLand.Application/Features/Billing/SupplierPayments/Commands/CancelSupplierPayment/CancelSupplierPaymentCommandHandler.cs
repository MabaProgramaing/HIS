using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.CancelSupplierPayment;

/// <summary>Mirrors <c>CancelCustomerPaymentCommandHandler</c> for the AP side.</summary>
public sealed class CancelSupplierPaymentCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CancelSupplierPaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CancelSupplierPaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await dbContext.SupplierPayments
            .Include(p => p.Allocations)
            .Include(p => p.CreditApplications)
            .Include(p => p.Refunds)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (payment is null)
            return Result.Failure<Guid>(Error.NotFound("SupplierPayment.NotFound", $"Supplier payment '{request.Id}' was not found."));

        if (payment.Status != SupplierPaymentStatus.Posted)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.AlreadyCancelled", $"Payment '{payment.Number}' is already {payment.Status}."));

        if (payment.CreditApplications.Count > 0)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.HasCreditApplications", $"Cannot cancel payment '{payment.Number}' -- {payment.CreditApplications.Count} credit application(s) have already drawn against it."));

        if (payment.Refunds.Count > 0)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.HasRefunds", $"Cannot cancel payment '{payment.Number}' -- {payment.Refunds.Count} refund(s) have already been issued against it."));

        var originalEntry = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == payment.JournalEntryId, cancellationToken);

        if (originalEntry is null)
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.MissingJournalEntry", $"Payment '{payment.Number}' has no journal entry to reverse."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "SupplierPayment.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var invoiceIds = payment.Allocations.Select(a => a.PurchaseInvoiceId).ToList();
        var invoices = await dbContext.PurchaseInvoices.Where(i => invoiceIds.Contains(i.Id)).ToListAsync(cancellationToken);
        var invoicesById = invoices.ToDictionary(i => i.Id);

        JournalEntry reversal;

        try
        {
            reversal = JournalEntry.CreateReversal(
                originalEntry,
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FiscalPeriodId,
                request.EntryDate,
                request.Description ?? $"Reversal of payment {payment.Number}");

            reversal.SubmitForApproval();
            reversal.Approve();
            reversal.Post(dateTimeProvider.UtcNow);

            originalEntry.MarkReversed(reversal.Id);

            foreach (var allocation in payment.Allocations)
                invoicesById[allocation.PurchaseInvoiceId].UndoPayment(allocation.Amount, allocation.BaseAmount);

            payment.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SupplierPayment.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(reversal, cancellationToken);
        unitOfWork.Repository<JournalEntry>().Update(originalEntry);
        unitOfWork.Repository<SupplierPayment>().Update(payment);

        foreach (var invoice in invoices)
            unitOfWork.Repository<PurchaseInvoice>().Update(invoice);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reversal.Id);
    }
}
