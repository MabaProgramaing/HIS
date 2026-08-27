using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;

/// <summary>The first place a business document (rather than a human directly) produces a Journal
/// Entry (spec §85 Financial Events -- still just this one hardcoded path, not a general Financial
/// Event Layer/Outbox yet, spec §165-167). The resulting entry is a straightforward Dr Receivable /
/// Cr Revenue (spec §11) and, like a reversal, doesn't need separate human review before posting --
/// it's the accounting mechanics of an already-decided business event (issuing the invoice), so this
/// drives it straight through Submit/Approve/Post in one call.</summary>
public sealed class PostSalesInvoiceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PostSalesInvoiceCommand, Result>
{
    public async Task<Result> Handle(PostSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("SalesInvoice.NotFound", $"Sales invoice '{request.Id}' was not found."));

        var customer = await dbContext.Customers.AsNoTracking()
            .FirstAsync(c => c.Id == invoice.CustomerId, cancellationToken);

        if (customer.CreditLimit > 0)
        {
            var outstandingBalance = await dbContext.SalesInvoices.AsNoTracking()
                .Where(i => i.CustomerId == invoice.CustomerId
                    && i.Id != invoice.Id
                    && (i.Status == SalesInvoiceStatus.Posted || i.Status == SalesInvoiceStatus.PartiallyPaid))
                .Select(i => i.Amount - i.AmountPaid)
                .ToListAsync(cancellationToken);

            var projectedBalance = outstandingBalance.Sum() + invoice.Amount;

            if (projectedBalance > customer.CreditLimit)
                return Result.Failure(Error.Validation(
                    "SalesInvoice.CreditLimitExceeded",
                    $"Posting invoice '{invoice.Number}' would bring {customer.Name}'s outstanding balance to {projectedBalance}, exceeding their credit limit of {customer.CreditLimit}."));
        }

        var baseCurrency = await dbContext.Currencies.AsNoTracking()
            .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure(Error.Validation("SalesInvoice.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == invoice.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure(Error.Validation(
                "SalesInvoice.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            invoice.FiscalPeriodId,
            invoice.InvoiceDate,
            $"Sales invoice {invoice.Number}",
            sourceType: "SalesInvoice",
            sourceId: invoice.Id);

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(
                invoice.ReceivableAccountId, invoice.Amount, 0m, baseCurrency.Code, 1m, invoice.Amount, 0m));
            journalEntry.AddLine(JournalEntryLine.Create(
                invoice.RevenueAccountId, 0m, invoice.Amount, baseCurrency.Code, 1m, 0m, invoice.Amount));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            invoice.MarkPosted(journalEntry.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("SalesInvoice.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        unitOfWork.Repository<SalesInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
