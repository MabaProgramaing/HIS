using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CostCenters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CostCenters.Queries.GetCostCenterById;

public sealed class GetCostCenterByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCostCenterByIdQuery, Result<CostCenterDto>>
{
    public async Task<Result<CostCenterDto>> Handle(GetCostCenterByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.CostCenters
            .AsNoTracking()
            .Where(c => c.Id == request.Id)
            .Join(dbContext.Facilities.AsNoTracking(), c => c.FacilityId, f => f.Id, (c, f) => new CostCenterDto(
                c.Id, c.FacilityId, f.Name, c.Code, c.Name, c.ArabicName, c.IsActive, c.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<CostCenterDto>(Error.NotFound("CostCenter.NotFound", $"Cost center '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
