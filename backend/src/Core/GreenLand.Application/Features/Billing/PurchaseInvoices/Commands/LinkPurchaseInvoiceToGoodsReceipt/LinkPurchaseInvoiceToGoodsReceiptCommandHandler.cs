using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.LinkPurchaseInvoiceToGoodsReceipt;

public sealed class LinkPurchaseInvoiceToGoodsReceiptCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<LinkPurchaseInvoiceToGoodsReceiptCommand, Result>
{
    public async Task<Result> Handle(LinkPurchaseInvoiceToGoodsReceiptCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PurchaseInvoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.PurchaseInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure(Error.NotFound("PurchaseInvoice.NotFound", $"Purchase invoice '{request.PurchaseInvoiceId}' was not found."));

        var referenceExists = await dbContext.PurchaseInvoiceReferences.AsNoTracking()
            .AnyAsync(r => r.Id == request.PurchaseInvoiceReferenceId, cancellationToken);

        if (!referenceExists)
            return Result.Failure(Error.Validation(
                "PurchaseInvoice.InvalidReference", $"Purchase invoice reference '{request.PurchaseInvoiceReferenceId}' was not found."));

        var alreadyLinked = await dbContext.PurchaseInvoices.AsNoTracking()
            .AnyAsync(i => i.PurchaseInvoiceReferenceId == request.PurchaseInvoiceReferenceId && i.Id != request.PurchaseInvoiceId, cancellationToken);

        if (alreadyLinked)
            return Result.Failure(Error.Conflict(
                "PurchaseInvoice.ReferenceAlreadyLinked", "This goods receipt is already linked to another purchase invoice."));

        // Central fallback only (FacilityId == null) -- PurchaseInvoice has no facility concept of
        // its own to resolve a facility-specific override against.
        var grniAccountId = await dbContext.InventoryPostingAccountMaps.AsNoTracking()
            .Where(m => m.Purpose == InventoryPostingPurpose.GoodsReceivedNotInvoiced && m.IsActive && m.FacilityId == null)
            .Select(m => m.AccountId)
            .FirstOrDefaultAsync(cancellationToken);

        if (grniAccountId == Guid.Empty)
            return Result.Failure(Error.Validation(
                "PurchaseInvoice.GrniAccountNotConfigured", "No Goods-Received-Not-Invoiced account is configured for Inventory postings yet."));

        var grniAccount = await dbContext.Accounts.AsNoTracking().FirstAsync(a => a.Id == grniAccountId, cancellationToken);

        if (!grniAccount.IsPostingAccount || !grniAccount.IsActive)
            return Result.Failure(Error.Validation(
                "PurchaseInvoice.GrniAccountInvalid", $"The configured Goods-Received-Not-Invoiced account '{grniAccount.Code}' must be an active posting account."));

        try
        {
            invoice.LinkToGoodsReceipt(request.PurchaseInvoiceReferenceId, grniAccountId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseInvoice.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<PurchaseInvoice>().Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
