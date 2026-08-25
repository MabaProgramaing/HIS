using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Suppliers.DTOs;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Suppliers.Queries.GetSupplierScorecard;

/// <summary>
/// Computes the 3-criteria supplier scorecard live from PurchaseOrder/PurchaseOrderLine/GoodsReceipt/
/// GoodsReceiptLine data -- see SupplierScorecardCalculator for the shared computation and
/// SupplierScorecardDto's doc comments for why this is a live query, not a stored entity.
/// </summary>
public sealed class GetSupplierScorecardQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSupplierScorecardQuery, Result<SupplierScorecardDto>>
{
    public async Task<Result<SupplierScorecardDto>> Handle(GetSupplierScorecardQuery request, CancellationToken cancellationToken)
    {
        var supplierExists = await dbContext.Suppliers.AsNoTracking()
            .AnyAsync(s => s.Id == request.SupplierId, cancellationToken);

        if (!supplierExists)
            return Result.Failure<SupplierScorecardDto>(
                Error.NotFound("Supplier.NotFound", $"Supplier '{request.SupplierId}' was not found."));

        var results = await SupplierScorecardCalculator.ComputeAsync(dbContext, [request.SupplierId], cancellationToken);

        return Result.Success(results[0]);
    }
}
