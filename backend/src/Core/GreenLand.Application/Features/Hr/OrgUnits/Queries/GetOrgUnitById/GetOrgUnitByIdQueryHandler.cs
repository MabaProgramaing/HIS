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
            join h in dbContext.Employees.AsNoTracking() on u.HeadEmployeeId equals h.Id into heads
            from h in heads.DefaultIfEmpty()
            select new OrgUnitDto(
                u.Id, u.FacilityId, f.Name, u.ParentId, p != null ? p.Name : null,
                u.Code, u.Name, u.ArabicName, u.Type.ToString(),
                u.CostCenterId, cc != null ? cc.Name : null, u.IsActive, u.CreatedAt,
                u.HeadEmployeeId, h != null ? h.Name.FirstName + " " + h.Name.LastName : null))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<OrgUnitDto>(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
