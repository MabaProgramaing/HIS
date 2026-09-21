using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Suppliers.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Suppliers.Queries.ListSuppliers;

public sealed class ListSuppliersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSuppliersQuery, Result<IReadOnlyList<SupplierDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierDto>>> Handle(ListSuppliersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.BillingSuppliers.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        var suppliers = await query
            .OrderBy(s => s.Code)
            .Select(s => new SupplierDto(
                s.Id, s.Code, s.Name, s.Email, s.PaymentTermsDays, s.IsActive,
                s.ProcurementStatus.ToString(), s.ProcurementStatusReason))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SupplierDto>>(suppliers);
    }
}
