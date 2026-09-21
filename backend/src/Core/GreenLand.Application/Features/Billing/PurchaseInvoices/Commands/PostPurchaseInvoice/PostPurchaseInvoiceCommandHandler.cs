using GreenLand.Application.Common.Behaviors;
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

        var supplier = await dbContext.BillingSuppliers.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == invoice.SupplierId, cancellationToken);

        if (supplier is not null && supplier.ProcurementStatus != SupplierProcurementStatus.Approved)
        {
            return Result.Failure(Error.Validation(
                "PurchaseInvoice.SupplierNotApproved",
                $"Supplier '{supplier.Code}' is {supplier.ProcurementStatus}: {supplier.ProcurementStatusReason}"));
        }

        // Purchase limit (spec §122): what is already owed to this supplier plus this invoice may not pass the limit. Checked
        // for every supplier that has one, the same way a customer's credit limit is checked when a sales invoice posts.
        if (supplier?.PurchaseLimit is { } purchaseLimit)
        {
            var alreadyOwed = (await dbContext.PurchaseInvoices.AsNoTracking()
                    .Where(i => i.SupplierId == invoice.SupplierId && i.Id != invoice.Id
                        && (i.Status == PurchaseInvoiceStatus.Posted || i.Status == PurchaseInvoiceStatus.PartiallyPaid))
                    .Select(i => i.Amount - i.AmountPaid - i.AmountCredited)
                    .ToListAsync(cancellationToken))
                .Sum();

            var projected = alreadyOwed + invoice.Amount;

            if (projected > purchaseLimit)
            {
                return Result.Failure(Error.Validation(
                    "PurchaseInvoice.PurchaseLimitExceeded",
                    $"Posting invoice '{invoice.Number}' would bring what is owed to {supplier.Name} to {projected:0.##}, exceeding their purchase limit of {purchaseLimit:0.##}."));
            }
        }

        var reference = invoice.PurchaseInvoiceReferenceId is { } referenceId
            ? await dbContext.PurchaseInvoiceReferences.AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == referenceId, cancellationToken)
            : null;

        var match = PurchaseMatchPolicy.Evaluate(invoice, reference);

        if (!match.MayPost)
        {
            return Result.Failure(Error.Conflict(
                "PurchaseInvoice.MatchVariance",
                $"The three-way match failed and has not been overridden. {match.Detail}"));
        }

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

            // The pipeline's Budget Control (spec §54) only sees entries someone posts by hand; this one is built here, so
            // without this an invoice could push a budgeted expense account past its budget unchallenged.
            if (await BudgetControlCheck.FindFirstViolationAsync(dbContext, journalEntry, cancellationToken) is { } budgetViolation)
                return Result.Failure(budgetViolation);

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
