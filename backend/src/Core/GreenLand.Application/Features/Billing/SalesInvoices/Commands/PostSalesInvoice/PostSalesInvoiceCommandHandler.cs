using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts;
using GreenLand.Application.Features.Billing.Tax;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;

/// <summary>The first place a business document (rather than a human directly) produces a Journal
/// Entry (spec §85 Financial Events -- still just this one hardcoded path, not a general Financial
/// Event Layer/Outbox yet, spec §165-167). The resulting entry is Dr Receivable for the grand total,
/// Cr Revenue for the lines' net amounts (one line per revenue account), Cr the tax account for the
/// tax (spec §11, §39), with a <see cref="TaxTransaction"/> per taxed line and tax code pointing at it.
/// Like a reversal, it doesn't need separate human review before posting -- it's the accounting
/// mechanics of an already-decided business event (issuing the invoice), so this drives it straight
/// through Submit/Approve/Post in one call.</summary>
public sealed class PostSalesInvoiceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PostSalesInvoiceCommand, Result>
{
    public async Task<Result> Handle(PostSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices
            .Include(i => i.Lines)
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

        var pricing = new InvoicePricingResolver(dbContext);
        var lines = invoice.Lines.OrderBy(l => l.LineNumber).ToList();

        var unchanged = await pricing.VerifyUnchangedAsync(
            new InvoiceHeaderSpec(
                DiscountDirection.Sales, invoice.InvoiceDate, invoice.CustomerId, null, invoice.ContractId,
                invoice.DiscountRuleSetId, invoice.HeaderDiscountType, invoice.HeaderDiscountValue),
            lines.Select(l => new InvoiceLineSpec(
                l.ItemId, l.Description, l.Quantity, l.UnitPrice, l.RevenueAccountId, l.TaxCodeId, l.TaxGroupId,
                l.DiscountType, l.DiscountValue, l.DiscountRuleSetId)).ToList(),
            invoice.DiscountPartyFor,
            (i, priced) => lines[i].IsPricedAs(priced),
            cancellationToken);

        if (unchanged.IsFailure)
            return unchanged;

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            invoice.FiscalPeriodId,
            invoice.InvoiceDate,
            $"Sales invoice {invoice.Number}",
            sourceType: "SalesInvoice",
            sourceId: invoice.Id);

        var taxTransactions = await pricing.Tax.BuildTransactionsAsync(
            lines.Select(l => new TaxedInvoiceLine(l.LineNumber, l.TaxCodeId, l.TaxGroupId, l.TaxableAmount, l.TaxAmount)),
            TaxDirection.Output, invoice.InvoiceDate, invoice.FiscalPeriodId, journalEntry.Id, invoice.TaxAccountId, invoice.Number,
            cancellationToken);

        if (taxTransactions.IsFailure)
            return Result.Failure(taxTransactions.FirstError);

        try
        {
            var currency = baseCurrency.Code;

            journalEntry.AddLine(JournalEntryLine.Create(
                invoice.ReceivableAccountId, invoice.Amount, 0m, currency, 1m, invoice.Amount, 0m));

            foreach (var revenue in invoice.Lines.GroupBy(l => l.RevenueAccountId))
            {
                var net = revenue.Sum(l => l.NetAmount);
                journalEntry.AddLine(JournalEntryLine.Create(revenue.Key, 0m, net, currency, 1m, 0m, net));
            }

            if (invoice.TaxTotal > 0)
                journalEntry.AddLine(JournalEntryLine.Create(invoice.TaxAccountId!.Value, 0m, invoice.TaxTotal, currency, 1m, 0m, invoice.TaxTotal));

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

        foreach (var taxTransaction in taxTransactions.Value)
            await unitOfWork.Repository<TaxTransaction>().AddAsync(taxTransaction, cancellationToken);

        unitOfWork.Repository<SalesInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
