using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.LandedCosts;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.VoidPurchaseInvoice;

/// <summary>Voiding a Posted invoice reverses its Journal Entry (spec §158) rather than deleting
/// or editing the invoice -- the reversal posts into the invoice's own fiscal period, on
/// <see cref="VoidPurchaseInvoiceCommand.VoidDate"/>. Mirrors VoidSalesInvoiceCommandHandler.</summary>
public sealed class VoidPurchaseInvoiceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<VoidPurchaseInvoiceCommand, Result>
{
    public async Task<Result> Handle(VoidPurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PurchaseInvoices
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("PurchaseInvoice.NotFound", $"Purchase invoice '{request.Id}' was not found."));

        if (invoice.JournalEntryId is null)
            return Result.Failure(Error.Validation("PurchaseInvoice.NoJournalEntry", "This invoice has no posted journal entry to reverse."));

        var original = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == invoice.JournalEntryId, cancellationToken);

        if (original is null)
            return Result.Failure(Error.Validation("PurchaseInvoice.JournalEntryMissing", "The invoice's journal entry could not be found."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == invoice.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure(Error.Validation(
                "PurchaseInvoice.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        JournalEntry reversal;

        try
        {
            reversal = JournalEntry.CreateReversal(
                original,
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                invoice.FiscalPeriodId,
                request.VoidDate,
                $"Void of invoice {invoice.Number}");

            reversal.SubmitForApproval();
            reversal.Approve();
            reversal.Post(dateTimeProvider.UtcNow);

            original.MarkReversed(reversal.Id);
            invoice.MarkVoided(reversal.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseInvoice.InvalidTransition", ex.Message));
        }

        // The reversal debits the landed cost accrual back open, so its charges await another invoice again.
        await LandedCostInvoiceLinks.ReleaseAsync(dbContext, invoice, cancellationToken);

        await unitOfWork.Repository<JournalEntry>().AddAsync(reversal, cancellationToken);
        unitOfWork.Repository<JournalEntry>().Update(original);
        unitOfWork.Repository<PurchaseInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
