using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Queries.ListTaxCodes;

public sealed class ListTaxCodesQueryHandler(IApplicationDbContext dbContext) : IRequestHandler<ListTaxCodesQuery, Result<IReadOnlyList<TaxCodeDto>>>
{
    public async Task<Result<IReadOnlyList<TaxCodeDto>>> Handle(ListTaxCodesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.TaxCodes.AsNoTracking().AsQueryable();

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        var taxCodes = await query.OrderBy(t => t.Code)
            .Select(t => new TaxCodeDto(t.Id, t.Code, t.Name, t.Rate, t.EffectiveFrom, t.EffectiveTo, t.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<TaxCodeDto>>(taxCodes);
    }
}
