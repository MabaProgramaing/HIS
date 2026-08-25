using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;

/// <summary>The AP mirror of <c>PostSalesInvoiceCommandHandler</c> -- another Financial Event
/// (spec §85) where a business document, not a human, produces a Journal Entry. The resulting
/// entry is Dr Expense / Cr Payable (spec §11, flipped from AR's Dr Receivable / Cr Revenue) and,
/// like the AR side, drives straight through Submit/Approve/Post in one call since it's the
/// accounting mechanics of an already-decided business event, not a novel entry needing review.</summary>
public sealed class PostPurchaseInvoiceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PostPurchaseInvoiceCommand, Result>
{
    public async Task<Result> Handle(PostPurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PurchaseInvoices
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("PurchaseInvoice.NotFound", $"Purchase invoice '{request.Id}' was not found."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking()
            .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure(Error.Validation("PurchaseInvoice.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == invoice.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure(Error.Validation(
                "PurchaseInvoice.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            invoice.FiscalPeriodId,
            invoice.InvoiceDate,
            $"Purchase invoice {invoice.Number}",
            sourceType: "PurchaseInvoice",
            sourceId: invoice.Id);

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(
                invoice.ExpenseAccountId, invoice.Amount, 0m, baseCurrency.Code, 1m, invoice.Amount, 0m));
            journalEntry.AddLine(JournalEntryLine.Create(
                invoice.PayableAccountId, 0m, invoice.Amount, baseCurrency.Code, 1m, 0m, invoice.Amount));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            invoice.MarkPosted(journalEntry.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseInvoice.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        unitOfWork.Repository<PurchaseInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
