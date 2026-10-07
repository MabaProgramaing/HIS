using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Insurance;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.VoidSalesInvoice;

/// <summary>Voiding a Posted invoice reverses its Journal Entry (spec §158) rather than deleting
/// or editing the invoice -- the reversal posts into the invoice's own fiscal period, on
/// <see cref="VoidSalesInvoiceCommand.VoidDate"/>. An invoice raised from a Sales Order hands its
/// quantities back to the order, so the goods can be invoiced again.</summary>
public sealed class VoidSalesInvoiceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<VoidSalesInvoiceCommand, Result>
{
    public async Task<Result> Handle(VoidSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("SalesInvoice.NotFound", $"Sales invoice '{request.Id}' was not found."));

        if (invoice.JournalEntryId is null)
            return Result.Failure(Error.Validation("SalesInvoice.NoJournalEntry", "This invoice has no posted journal entry to reverse."));

        var original = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == invoice.JournalEntryId, cancellationToken);

        if (original is null)
            return Result.Failure(Error.Validation("SalesInvoice.JournalEntryMissing", "The invoice's journal entry could not be found."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == invoice.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure(Error.Validation(
                "SalesInvoice.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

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
            await SalesOrderInvoicing.HandBackAsync(dbContext, invoice, cancellationToken);
            await VisitCharges.HandBackAsync(dbContext, unitOfWork, invoice.Id, cancellationToken);
            await InsuranceClaims.HandBackAsync(dbContext, unitOfWork, invoice.Id, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("SalesInvoice.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(reversal, cancellationToken);
        unitOfWork.Repository<JournalEntry>().Update(original);
        unitOfWork.Repository<SalesInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
