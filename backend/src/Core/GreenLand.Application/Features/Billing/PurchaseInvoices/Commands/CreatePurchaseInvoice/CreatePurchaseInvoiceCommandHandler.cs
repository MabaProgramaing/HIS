using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PostingRules;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;

public sealed class CreatePurchaseInvoiceCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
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

        var fiscalPeriodExists = await dbContext.FiscalPeriods.AsNoTracking()
            .AnyAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (!fiscalPeriodExists)
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.InvalidFiscalPeriod", "The specified fiscal period does not exist."));

        var resolved = await PostingRuleResolver.ResolveAsync(
            dbContext, PostingRuleEvents.PurchaseInvoicePosted, request.ExpenseAccountId, request.PayableAccountId, cancellationToken);

        if (resolved.MissingSide is not null)
            return Result.Failure<Guid>(PostingRuleResolver.NoAccountError(resolved.MissingSide, PostingRuleEvents.PurchaseInvoicePosted));

        var expenseAccountId = resolved.DebitAccountId!.Value;
        var payableAccountId = resolved.CreditAccountId!.Value;

        var accountIds = new[] { payableAccountId, expenseAccountId };

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
            .ToListAsync(cancellationToken);

        if (accounts.Count != accountIds.Distinct().Count())
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.InvalidAccount", "One or more specified accounts do not exist."));

        var badAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount || !a.IsActive);

        if (badAccount is not null)
            return Result.Failure<Guid>(Error.Validation(
                "PurchaseInvoice.InvalidAccount", $"Account '{badAccount.Code}' must be an active posting account."));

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

        PurchaseInvoice invoice;

        try
        {
            invoice = PurchaseInvoice.Create(
                id => $"PINV-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.SupplierId,
                request.FiscalPeriodId,
                request.InvoiceDate,
                payableAccountId,
                expenseAccountId,
                request.Amount,
                request.Description,
                request.SupplierInvoiceNumber);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.Invalid", ex.Message));
        }

        await unitOfWork.Repository<PurchaseInvoice>().AddAsync(invoice, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(invoice.Id);
    }
}
