using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffingStandards.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Queries.GetStaffingStandardById;

public sealed class GetStaffingStandardByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStaffingStandardByIdQuery, Result<StaffingStandardDto>>
{
    public async Task<Result<StaffingStandardDto>> Handle(GetStaffingStandardByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from s in dbContext.StaffingStandards.AsNoTracking()
            where s.Id == request.Id
            join u in dbContext.OrgUnits.AsNoTracking() on s.OrgUnitId equals u.Id
            join j in dbContext.Jobs.AsNoTracking() on s.JobId equals j.Id
            select new StaffingStandardDto(
                s.Id, s.OrgUnitId, u.Name, s.JobId, j.Name, s.MetricType.ToString(), s.WorkloadUnitsPerStaff,
                s.EffectiveFrom, s.EffectiveTo, s.IsActive, s.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<StaffingStandardDto>(Error.NotFound("StaffingStandard.NotFound", $"Staffing standard '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
