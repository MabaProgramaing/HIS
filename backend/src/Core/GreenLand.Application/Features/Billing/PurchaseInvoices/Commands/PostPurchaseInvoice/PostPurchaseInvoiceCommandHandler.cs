using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Discounts;
using GreenLand.Application.Features.Billing.Tax;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;

/// <summary>The AP mirror of <c>PostSalesInvoiceCommandHandler</c> -- another Financial Event
/// (spec §85) where a business document, not a human, produces a Journal Entry. The resulting
/// entry is Dr Expense (or GRNI) for the lines' net amounts, one line per account, Dr the input tax
/// account for the tax, Cr Payable for the grand total (spec §11, §39), with a
/// <see cref="TaxTransaction"/> per taxed line and tax code pointing at it; and,
/// like the AR side, drives straight through Submit/Approve/Post in one call since it's the
/// accounting mechanics of an already-decided business event, not a novel entry needing review. A
/// foreign-currency invoice converts the same way as the sales side (see <see cref="InvoicePostingAmounts"/>).</summary>
public sealed class PostPurchaseInvoiceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PostPurchaseInvoiceCommand, Result>
{
    public async Task<Result> Handle(PostPurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PurchaseInvoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("PurchaseInvoice.NotFound", $"Purchase invoice '{request.Id}' was not found."));

        var supplier = await dbContext.BillingSuppliers.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == invoice.SupplierId, cancellationToken);

        var currencyContext = await DocumentCurrencies.ForDocumentAsync(
            dbContext, invoice.CurrencyCode, invoice.ExchangeRate, invoice.ExchangeRateDate, invoice.ExchangeRateSource, invoice.InvoiceDate,
            cancellationToken);

        if (currencyContext.IsFailure)
            return currencyContext;

        var money = currencyContext.Value;

        if (supplier is not null && supplier.ProcurementStatus != SupplierProcurementStatus.Approved)
        {
            return Result.Failure(Error.Validation(
                "PurchaseInvoice.SupplierNotApproved",
                $"Supplier '{supplier.Code}' is {supplier.ProcurementStatus}: {supplier.ProcurementStatusReason}"));
        }

        // Purchase limit (spec §122): what is already owed to this supplier plus this invoice may not pass the limit. Checked
        // for every supplier that has one, the same way a customer's credit limit is checked when a sales invoice posts.
        // The limit, like every open balance it is compared with, is in the base currency.
        if (supplier?.PurchaseLimit is { } purchaseLimit)
        {
            var alreadyOwed = (await dbContext.PurchaseInvoices.AsNoTracking()
                    .Where(i => i.SupplierId == invoice.SupplierId && i.Id != invoice.Id
                        && (i.Status == PurchaseInvoiceStatus.Posted || i.Status == PurchaseInvoiceStatus.PartiallyPaid))
                    .Select(i => i.BaseAmount - i.BaseAmountSettled)
                    .ToListAsync(cancellationToken))
                .Sum();

            var projected = alreadyOwed + money.ToBase(invoice.Amount);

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

        var match = PurchaseMatchPolicy.Evaluate(
            invoice, reference, await PurchaseMatchPolicy.ReceiptLinesAsync(dbContext, reference, cancellationToken));

        if (!match.MayPost)
        {
            return Result.Failure(Error.Conflict(
                "PurchaseInvoice.MatchVariance",
                $"The three-way match failed and has not been overridden. {match.Detail}"));
        }

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == invoice.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure(Error.Validation(
                "PurchaseInvoice.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var pricing = new InvoicePricingResolver(dbContext);
        var lines = invoice.Lines.OrderBy(l => l.LineNumber).ToList();

        var unchanged = await pricing.VerifyUnchangedAsync(
            new InvoiceHeaderSpec(
                DiscountDirection.Purchase, invoice.InvoiceDate, null, invoice.SupplierId, invoice.ContractId,
                invoice.DiscountRuleSetId, invoice.HeaderDiscountType, invoice.HeaderDiscountValue, invoice.ExchangeRate),
            lines.Select(l => new InvoiceLineSpec(
                l.ItemId, l.Description, l.Quantity, l.UnitPrice, l.ExpenseAccountId, l.TaxCodeId, l.TaxGroupId,
                l.DiscountType, l.DiscountValue, l.DiscountRuleSetId)).ToList(),
            _ => invoice.DiscountPartyFor(),
            (i, priced) => lines[i].IsPricedAs(priced),
            cancellationToken);

        if (unchanged.IsFailure)
            return unchanged;

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            invoice.FiscalPeriodId,
            invoice.InvoiceDate,
            $"Purchase invoice {invoice.Number}",
            sourceType: "PurchaseInvoice",
            sourceId: invoice.Id);

        var taxTransactions = await pricing.Tax.BuildTransactionsAsync(
            lines.Select(l => new TaxedInvoiceLine(l.LineNumber, l.TaxCodeId, l.TaxGroupId, l.TaxableAmount, l.TaxAmount)),
            TaxDirection.Input, invoice.InvoiceDate, invoice.FiscalPeriodId, journalEntry.Id, invoice.TaxAccountId, invoice.Number,
            cancellationToken, money.Currency.IsBaseCurrency ? null : money.ToBase);

        if (taxTransactions.IsFailure)
            return Result.Failure(taxTransactions.FirstError);

        try
        {
            var amounts = InvoicePostingAmounts.Split(
                money, invoice.Amount, invoice.TaxTotal, taxTransactions.Value,
                invoice.Lines.GroupBy(l => l.ExpenseAccountId).Select(g => (g.Key, g.Sum(l => l.NetAmount))).ToList());
            var (currency, rate) = (money.Currency.Code, money.Currency.Rate);

            foreach (var (accountId, net, baseNet) in amounts.Accounts)
                journalEntry.AddLine(JournalEntryLine.Create(accountId, net, 0m, currency, rate, baseNet, 0m, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            if (invoice.TaxTotal > 0)
                journalEntry.AddLine(JournalEntryLine.Create(invoice.TaxAccountId!.Value, invoice.TaxTotal, 0m, currency, rate, amounts.TaxBase, 0m, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            journalEntry.AddLine(JournalEntryLine.Create(
                invoice.PayableAccountId, 0m, invoice.Amount, currency, rate, 0m, amounts.DocumentBase, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            // The pipeline's Budget Control (spec §54) only sees entries someone posts by hand; this one is built here, so
            // without this an invoice could push a budgeted expense account past its budget unchallenged.
            if (await BudgetControlCheck.FindFirstViolationAsync(dbContext, journalEntry, cancellationToken) is { } budgetViolation)
                return Result.Failure(budgetViolation);

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            invoice.MarkPosted(journalEntry.Id, amounts.DocumentBase);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseInvoice.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("PurchaseInvoice.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);

        foreach (var taxTransaction in taxTransactions.Value)
        {
            taxTransaction.AssignCompany(invoice.CompanyId);
            await unitOfWork.Repository<TaxTransaction>().AddAsync(taxTransaction, cancellationToken);
        }

        unitOfWork.Repository<PurchaseInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
