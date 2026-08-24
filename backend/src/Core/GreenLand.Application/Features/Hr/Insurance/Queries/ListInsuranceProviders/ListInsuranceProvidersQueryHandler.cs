using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Insurance.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Insurance.Queries.ListInsuranceProviders;

public sealed class ListInsuranceProvidersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInsuranceProvidersQuery, Result<List<InsuranceProviderDto>>>
{
    public async Task<Result<List<InsuranceProviderDto>>> Handle(ListInsuranceProvidersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.InsuranceProviders.AsNoTracking();

        if (request.IsActive is not null)
            query = query.Where(p => p.IsActive == request.IsActive);

        var items = await query
            .OrderBy(p => p.Name)
            .Select(p => new InsuranceProviderDto(p.Id, p.Code, p.Name, p.ContactInfo, p.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
