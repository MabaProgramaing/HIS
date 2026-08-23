using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OrgUnits.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OrgUnits.Queries.GetOrgUnitById;

public sealed class GetOrgUnitByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOrgUnitByIdQuery, Result<OrgUnitDto>>
{
    public async Task<Result<OrgUnitDto>> Handle(GetOrgUnitByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from u in dbContext.OrgUnits.AsNoTracking()
            where u.Id == request.Id
            join f in dbContext.Facilities.AsNoTracking() on u.FacilityId equals f.Id
            join p in dbContext.OrgUnits.AsNoTracking() on u.ParentId equals p.Id into parents
            from p in parents.DefaultIfEmpty()
            join cc in dbContext.CostCenters.AsNoTracking() on u.CostCenterId equals cc.Id into costCenters
            from cc in costCenters.DefaultIfEmpty()
            select new OrgUnitDto(
                u.Id, u.FacilityId, f.Name, u.ParentId, p != null ? p.Name : null,
                u.Code, u.Name, u.ArabicName, u.Type.ToString(),
                u.CostCenterId, cc != null ? cc.Name : null, u.IsActive, u.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<OrgUnitDto>(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
