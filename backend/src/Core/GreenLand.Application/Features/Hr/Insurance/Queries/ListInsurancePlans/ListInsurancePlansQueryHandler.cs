using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Insurance.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Insurance.Queries.ListInsurancePlans;

public sealed class ListInsurancePlansQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInsurancePlansQuery, Result<List<InsurancePlanDto>>>
{
    public async Task<Result<List<InsurancePlanDto>>> Handle(ListInsurancePlansQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.InsurancePlans.AsNoTracking();

        if (request.InsuranceProviderId is not null)
            query = query.Where(p => p.InsuranceProviderId == request.InsuranceProviderId);

        if (request.CoverageType is not null)
            query = query.Where(p => p.CoverageType == request.CoverageType);

        if (request.IsActive is not null)
            query = query.Where(p => p.IsActive == request.IsActive);

        var items = await (
            from p in query
            join pr in dbContext.InsuranceProviders.AsNoTracking() on p.InsuranceProviderId equals pr.Id
            orderby p.Name
            select new InsurancePlanDto(
                p.Id, p.InsuranceProviderId, pr.Name, p.Code, p.Name, p.CoverageType.ToString(),
                p.DefaultEmployeeContribution, p.DefaultEmployerContribution, p.CoverageDetails, p.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
