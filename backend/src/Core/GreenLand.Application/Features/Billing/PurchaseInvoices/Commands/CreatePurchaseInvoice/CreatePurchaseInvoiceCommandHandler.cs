using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Discounts;
using GreenLand.Application.Features.Billing.Numbering;
using GreenLand.Application.Features.Billing.PostingRules;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;

public sealed class CreatePurchaseInvoiceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePurchaseInvoiceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var supplier = await dbContext.BillingSuppliers.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SupplierId, cancellationToken);

        if (supplier is null)
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.InvalidSupplier", "The specified supplier does not exist."));

        if (!supplier.IsActive)
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.InactiveSupplier", "The specified supplier is deactivated."));

        if (supplier.ProcurementStatus != SupplierProcurementStatus.Approved)
        {
            return Result.Failure<Guid>(Error.Validation(
                "PurchaseInvoice.SupplierNotApproved",
                $"Supplier '{supplier.Code}' is {supplier.ProcurementStatus}: {supplier.ProcurementStatusReason}"));
        }

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null)
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.InvalidFiscalPeriod", "The specified fiscal period does not exist."));

        var resolved = await PostingRuleResolver.ResolveAsync(
            dbContext, PostingRuleEvents.PurchaseInvoicePosted, request.ExpenseAccountId, request.PayableAccountId, cancellationToken);

        if (resolved.MissingSide is not null)
            return Result.Failure<Guid>(PostingRuleResolver.NoAccountError(resolved.MissingSide, PostingRuleEvents.PurchaseInvoicePosted));

        var expenseAccountId = resolved.DebitAccountId!.Value;
        var payableAccountId = resolved.CreditAccountId!.Value;

        var isTaxed = request.Lines.Any(l => l.TaxCodeId is not null || l.TaxGroupId is not null);
        Guid? taxAccountId = null;

        if (isTaxed)
        {
            taxAccountId = await PostingRuleResolver.ResolveTaxAccountAsync(
                dbContext, PostingRuleEvents.PurchaseInvoicePosted, request.TaxAccountId, cancellationToken);

            if (taxAccountId is null)
                return Result.Failure<Guid>(PostingRuleResolver.NoAccountError("tax", PostingRuleEvents.PurchaseInvoicePosted));
        }

        var accountIds = new[] { payableAccountId, expenseAccountId, taxAccountId }
            .Concat(request.Lines.Select(l => l.ExpenseAccountId))
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
            .ToListAsync(cancellationToken);

        if (accounts.Count != accountIds.Count)
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.InvalidAccount", "One or more specified accounts do not exist."));

        var badAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount || !a.IsActive);

        if (badAccount is not null)
            return Result.Failure<Guid>(Error.Validation(
                "PurchaseInvoice.InvalidAccount", $"Account '{badAccount.Code}' must be an active posting account."));

        var itemIds = request.Lines.Where(l => l.ItemId is not null).Select(l => l.ItemId!.Value).Distinct().ToList();

        var activeItemCount = await dbContext.Items.AsNoTracking()
            .CountAsync(i => itemIds.Contains(i.Id) && i.IsActive, cancellationToken);

        if (activeItemCount != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.InvalidItem", "Every item on the invoice must exist and be active."));

        if (request.ContractId is { } contractId
            && !await dbContext.Contracts.AsNoTracking().AnyAsync(c => c.Id == contractId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.InvalidContract", "The specified contract does not exist or is deactivated."));
        }

        // Payables convert at the selling rate (spec §45); fixed discounts and minimums are converted at it too.
        var currency = await DocumentCurrencies.ForDraftAsync(
            dbContext, request.CurrencyCode ?? supplier.CurrencyCode, request.ExchangeRate, request.InvoiceDate, cancellationToken, ExchangeRateType.Selling);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var pricing = await new InvoicePricingResolver(dbContext).ResolveAsync(
            new InvoiceHeaderSpec(
                DiscountDirection.Purchase, request.InvoiceDate, null, request.SupplierId, request.ContractId,
                request.DiscountRuleSetId, request.DiscountType, request.DiscountValue, currency.Value?.Rate ?? 1m),
            request.Lines.Select(l => new InvoiceLineSpec(
                l.ItemId, l.Description, l.Quantity, l.UnitPrice, l.ExpenseAccountId, l.TaxCodeId, l.TaxGroupId,
                l.DiscountType, l.DiscountValue, l.DiscountRuleSetId)).ToList(),
            cancellationToken);

        if (pricing.IsFailure)
            return Result.Failure<Guid>(pricing.FirstError);

        // The same supplier invoice keyed twice would be paid twice (spec §102). Only a live invoice counts: a
        // cancelled or voided one was withdrawn, so its corrected replacement may carry the same number.
        if (PurchaseInvoice.NormalizeSupplierInvoiceNumber(request.SupplierInvoiceNumber) is { } supplierKey)
        {
            var existing = await dbContext.PurchaseInvoices.AsNoTracking()
                .Where(i => i.SupplierId == request.SupplierId && i.SupplierInvoiceKey == supplierKey
                    && i.Status != PurchaseInvoiceStatus.Cancelled && i.Status != PurchaseInvoiceStatus.Voided)
                .Select(i => new { i.Number, i.Status })
                .FirstOrDefaultAsync(cancellationToken);

            if (existing is not null)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "PurchaseInvoice.DuplicateSupplierInvoice",
                    $"Supplier '{supplier.Code}' invoice '{request.SupplierInvoiceNumber!.Trim()}' is already recorded as {existing.Number} ({existing.Status})."));
            }
        }


        if (request.CompanyId is { } companyId
            && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.InvalidCompany", "The specified company does not exist or is deactivated."));
        }

        if (await Branches.BranchChecks.InvalidAsync(dbContext, request.BranchId, "PurchaseInvoice", cancellationToken) is { } badBranch)
            return Result.Failure<Guid>(badBranch);

        var numbering = await DocumentNumberGenerator.GenerateNextAsync(
            dbContext, NumberingDocumentType.PurchaseInvoice, fiscalPeriod.FiscalYearId, cancellationToken);

        if (numbering.IsFailure)
            return Result.Failure<Guid>(numbering.FirstError);

        PurchaseInvoice invoice;

        try
        {
            invoice = PurchaseInvoice.Create(
                _ => numbering.Value.Number,
                request.SupplierId,
                request.FiscalPeriodId,
                request.InvoiceDate,
                payableAccountId,
                expenseAccountId,
                taxAccountId,
                request.Description,
                request.SupplierInvoiceNumber,
                request.ContractId,
                currency.Value,
                request.CompanyId);

            invoice.SetLines(pricing.Value.Lines, pricing.Value.Discounts);
            invoice.AssignBranch(request.BranchId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.Invalid", ex.Message));
        }

        if (numbering.Value.IsNewSequence)
            dbContext.BillingNumberingSequences.Add(numbering.Value.Sequence);

        await unitOfWork.Repository<PurchaseInvoice>().AddAsync(invoice, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(invoice.Id);
    }
}
