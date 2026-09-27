using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Credit;
using GreenLand.Application.Features.Billing.Currencies;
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
/// A foreign-currency invoice posts its own amounts in its currency at the rate it was drafted with (spec §44):
/// the receivable at the converted grand total, the tax at the base-currency tax the tax transactions record, and
/// revenue at the rest, shared over the revenue accounts -- so the entry balances in the base currency exactly.
/// Like a reversal, it doesn't need separate human review before posting -- it's the accounting
/// mechanics of an already-decided business event (issuing the invoice), so this drives it straight
/// through Submit/Approve/Post in one call.</summary>
public sealed class PostSalesInvoiceCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider, ICurrentUserService currentUser)
    : IRequestHandler<PostSalesInvoiceCommand, Result>
{
    public async Task<Result> Handle(PostSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("SalesInvoice.NotFound", $"Sales invoice '{request.Id}' was not found."));

        if (invoice.Status == SalesInvoiceStatus.Draft)
        {
            var creditCurrency = await DocumentCurrencies.ForDocumentAsync(
                dbContext, invoice.CurrencyCode, invoice.ExchangeRate, invoice.ExchangeRateDate, invoice.ExchangeRateSource, invoice.InvoiceDate,
                cancellationToken);

            if (creditCurrency.IsFailure)
                return creditCurrency;

            // Credit limits are in the base currency.
            var credit = await new CreditControl(dbContext, currentUser, dateTimeProvider).EnforceAsync(
                invoice.CustomerId, CreditDocumentType.SalesInvoice, invoice.Id, invoice.Number, creditCurrency.Value.ToBase(invoice.Amount),
                request.OverrideCreditLimit, "SalesInvoice", cancellationToken);

            if (credit.IsFailure)
                return credit;

            var controls = await new SalesControls.SalesControlEngine(dbContext, currentUser, dateTimeProvider).EnforceAsync(
                SalesControls.SalesControlDocuments.ForInvoice(invoice), request.OverrideSalesControls, "SalesInvoice", cancellationToken);

            if (controls.IsFailure)
                return controls;
        }

        var currencyContext = await DocumentCurrencies.ForDocumentAsync(
            dbContext, invoice.CurrencyCode, invoice.ExchangeRate, invoice.ExchangeRateDate, invoice.ExchangeRateSource, invoice.InvoiceDate,
            cancellationToken);

        if (currencyContext.IsFailure)
            return currencyContext;

        var money = currencyContext.Value;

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
                invoice.DiscountRuleSetId, invoice.HeaderDiscountType, invoice.HeaderDiscountValue, invoice.ExchangeRate),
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
            cancellationToken, money.Currency.IsBaseCurrency ? null : money.ToBase);

        if (taxTransactions.IsFailure)
            return Result.Failure(taxTransactions.FirstError);

        var discountAccountId = await SalesDiscountPosting.AccountAsync(dbContext, cancellationToken);

        try
        {
            var amounts = InvoicePostingAmounts.Split(
                money, invoice.Amount, invoice.TaxTotal, taxTransactions.Value,
                invoice.Lines.GroupBy(l => l.RevenueAccountId).Select(g => (g.Key, g.Sum(l => l.NetAmount))).ToList());

            journalEntry.AddLine(JournalEntryLine.Create(
                invoice.ReceivableAccountId, invoice.Amount, 0m, money.Currency.Code, money.Currency.Rate, amounts.DocumentBase, 0m, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            var (revenue, discount, discountBase) = SalesDiscountPosting.GrossUp(
                amounts.Accounts, SalesDiscountPosting.Ratios(invoice.Lines), discountAccountId, money.Rounding.Line, money.BaseRounding);

            foreach (var (accountId, net, baseNet) in revenue)
                journalEntry.AddLine(JournalEntryLine.Create(accountId, 0m, net, money.Currency.Code, money.Currency.Rate, 0m, baseNet, companyId: invoice.CompanyId, branchId: invoice.BranchId));

            if (discount != 0)
                journalEntry.AddLine(JournalEntryLine.Create(
                    discountAccountId!.Value, discount, 0m, money.Currency.Code, money.Currency.Rate, discountBase, 0m, "Sales discount", companyId: invoice.CompanyId, branchId: invoice.BranchId));

            if (invoice.TaxTotal > 0)
            {
                journalEntry.AddLine(JournalEntryLine.Create(
                    invoice.TaxAccountId!.Value, 0m, invoice.TaxTotal, money.Currency.Code, money.Currency.Rate, 0m, amounts.TaxBase, companyId: invoice.CompanyId, branchId: invoice.BranchId));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            invoice.MarkPosted(journalEntry.Id, amounts.DocumentBase);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("SalesInvoice.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("SalesInvoice.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);

        foreach (var taxTransaction in taxTransactions.Value)
        {
            taxTransaction.AssignCompany(invoice.CompanyId);
            await unitOfWork.Repository<TaxTransaction>().AddAsync(taxTransaction, cancellationToken);
        }

        unitOfWork.Repository<SalesInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
