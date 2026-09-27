using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Discounts;
using GreenLand.Application.Features.Billing.Numbering;
using GreenLand.Application.Features.Billing.PostingRules;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;

/// <summary>The Sales Order (and delivery) an invoice is raised from, with the order line behind each
/// invoice line in the same order as the command's lines.</summary>
internal sealed record SalesInvoiceSource(Guid SalesOrderId, Guid? DeliveryNoteId, IReadOnlyList<Guid> SalesOrderLineIds);

/// <summary>
/// Builds a Draft <see cref="SalesInvoice"/> without saving it -- account resolution from the posting
/// rules, validation, Discount Engine pricing and numbering. One path for a hand-keyed invoice and for one
/// raised from a Sales Order, so an order-sourced invoice cannot be drafted by different rules; the order
/// conversion only adds its own checks on the result before saving it.
/// </summary>
internal static class SalesInvoiceDrafting
{
    public sealed record Drafted(SalesInvoice Invoice, DocumentNumberGenerator.Resolution Numbering);

    public static async Task<Result<Drafted>> DraftAsync(
        IApplicationDbContext dbContext, CreateSalesInvoiceCommand request, SalesInvoiceSource? source, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);

        if (customer is null)
            return Fail("SalesInvoice.InvalidCustomer", "The specified customer does not exist.");

        if (!customer.IsActive)
            return Fail("SalesInvoice.InactiveCustomer", "The specified customer is deactivated.");

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null)
            return Fail("SalesInvoice.InvalidFiscalPeriod", "The specified fiscal period does not exist.");

        var resolved = await PostingRuleResolver.ResolveAsync(
            dbContext, PostingRuleEvents.SalesInvoicePosted, request.ReceivableAccountId, request.RevenueAccountId, cancellationToken);

        if (resolved.MissingSide is not null)
            return Result.Failure<Drafted>(PostingRuleResolver.NoAccountError(resolved.MissingSide, PostingRuleEvents.SalesInvoicePosted));

        var receivableAccountId = resolved.DebitAccountId!.Value;
        var revenueAccountId = resolved.CreditAccountId!.Value;

        var isTaxed = request.Lines.Any(l => l.TaxCodeId is not null || l.TaxGroupId is not null);
        Guid? taxAccountId = null;

        if (isTaxed)
        {
            taxAccountId = await PostingRuleResolver.ResolveTaxAccountAsync(
                dbContext, PostingRuleEvents.SalesInvoicePosted, request.TaxAccountId, cancellationToken);

            if (taxAccountId is null)
                return Result.Failure<Drafted>(PostingRuleResolver.NoAccountError("tax", PostingRuleEvents.SalesInvoicePosted));
        }

        var accountIds = new[] { receivableAccountId, revenueAccountId, taxAccountId }
            .Concat(request.Lines.Select(l => l.RevenueAccountId))
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
            .ToListAsync(cancellationToken);

        if (accounts.Count != accountIds.Count)
            return Fail("SalesInvoice.InvalidAccount", "One or more specified accounts do not exist.");

        var badAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount || !a.IsActive);

        if (badAccount is not null)
            return Fail("SalesInvoice.InvalidAccount", $"Account '{badAccount.Code}' must be an active posting account.");

        var itemIds = request.Lines.Where(l => l.ItemId is not null).Select(l => l.ItemId!.Value).Distinct().ToList();

        var activeItemCount = await dbContext.Items.AsNoTracking()
            .CountAsync(i => itemIds.Contains(i.Id) && i.IsActive, cancellationToken);

        if (activeItemCount != itemIds.Count)
            return Fail("SalesInvoice.InvalidItem", "Every item on the invoice must exist and be active.");

        if (request.ContractId is { } contractId
            && !await dbContext.Contracts.AsNoTracking().AnyAsync(c => c.Id == contractId && c.IsActive, cancellationToken))
        {
            return Fail("SalesInvoice.InvalidContract", "The specified contract does not exist or is deactivated.");
        }

        var pricing = await new InvoicePricingResolver(dbContext).ResolveAsync(
            new InvoiceHeaderSpec(
                DiscountDirection.Sales, request.InvoiceDate, request.CustomerId, null, request.ContractId,
                request.DiscountRuleSetId, request.DiscountType, request.DiscountValue),
            request.Lines.Select(l => new InvoiceLineSpec(
                l.ItemId, l.Description, l.Quantity, l.UnitPrice, l.RevenueAccountId, l.TaxCodeId, l.TaxGroupId,
                l.DiscountType, l.DiscountValue, l.DiscountRuleSetId)).ToList(),
            cancellationToken);

        if (pricing.IsFailure)
            return Result.Failure<Drafted>(pricing.FirstError);

        var drafts = source is null
            ? pricing.Value.Lines
            : pricing.Value.Lines.Select((draft, i) => draft with { SourceLineId = source.SalesOrderLineIds[i] }).ToList();

        // Sales orders are priced in the base currency, so an invoice raised from one is too, whatever the
        // customer's own currency -- converting agreed prices here would re-price what the customer accepted.
        var currency = source is not null
            ? await DocumentCurrencies.ForDraftAsync(dbContext, null, null, request.InvoiceDate, cancellationToken)
            : await DocumentCurrencies.ForDraftAsync(
                dbContext, request.CurrencyCode ?? customer.CurrencyCode, request.ExchangeRate, request.InvoiceDate, cancellationToken);

        if (currency.IsFailure)
            return Result.Failure<Drafted>(currency.FirstError);

        if (request.CompanyId is { } companyId
            && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
        {
            return Fail("SalesInvoice.InvalidCompany", "The specified company does not exist or is deactivated.");
        }

        if (await Branches.BranchChecks.InvalidAsync(dbContext, request.BranchId, "SalesInvoice", cancellationToken) is { } badBranch)
            return Result.Failure<Drafted>(badBranch);

        var numbering = await DocumentNumberGenerator.GenerateNextAsync(
            dbContext, NumberingDocumentType.SalesInvoice, fiscalPeriod.FiscalYearId, cancellationToken);

        if (numbering.IsFailure)
            return Result.Failure<Drafted>(numbering.FirstError);

        SalesInvoice invoice;

        try
        {
            invoice = SalesInvoice.Create(
                _ => numbering.Value.Number,
                request.CustomerId,
                request.FiscalPeriodId,
                request.InvoiceDate,
                receivableAccountId,
                revenueAccountId,
                taxAccountId,
                request.Description,
                request.ContractId,
                currency.Value,
                request.CompanyId);

            invoice.AssignBranch(request.BranchId);

            if (source is not null)
                invoice.RaiseFrom(source.SalesOrderId, source.DeliveryNoteId);

            invoice.SetLines(drafts, pricing.Value.Discounts);
        }
        catch (ArgumentException ex)
        {
            return Fail("SalesInvoice.Invalid", ex.Message);
        }

        return Result.Success(new Drafted(invoice, numbering.Value));
    }

    public static async Task AddAsync(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, Drafted drafted, CancellationToken cancellationToken)
    {
        if (drafted.Numbering.IsNewSequence)
            dbContext.BillingNumberingSequences.Add(drafted.Numbering.Sequence);

        await unitOfWork.Repository<SalesInvoice>().AddAsync(drafted.Invoice, cancellationToken);
    }

    private static Result<Drafted> Fail(string code, string message) => Result.Failure<Drafted>(Error.Validation(code, message));
}
