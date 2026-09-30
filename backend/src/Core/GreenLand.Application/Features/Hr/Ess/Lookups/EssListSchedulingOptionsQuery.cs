using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OrgUnits.DTOs;
using GreenLand.Application.Features.Hr.OrgUnits.Queries.ListOrgUnits;
using GreenLand.Application.Features.Hr.Shifts.DTOs;
using GreenLand.Application.Features.Hr.Shifts.Queries.ListShifts;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Ess.Lookups;

/// <summary>
/// The two catalogs spec §162's preference form needs and self-service had no way to read: the
/// shifts an employee can name a preference among, and the departments they can ask to work in.
/// Both are stored as ids by <c>EssSubmitMyPreferencesCommand</c>, so without a lookup the two
/// controls could not be built at all -- the submit side has existed since the feature shipped with
/// nothing able to fill it in.
///
/// Scoped to the caller's own facility, resolved from their current position rather than taken as a
/// parameter. An employee has no business enumerating another hospital's departments, and asking
/// them which facility they work at is a question the system can already answer.
/// </summary>
public sealed record EssListSchedulingOptionsQuery
    : IQuery<Result<SchedulingOptionsDto>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed record SchedulingOptionsDto(
    IReadOnlyList<ShiftDto> Shifts,
    IReadOnlyList<OrgUnitDto> Departments);

public sealed class EssListSchedulingOptionsQueryHandler(
    ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListSchedulingOptionsQuery, Result<SchedulingOptionsDto>>
{
    /// <summary>Matches the page size <see cref="ListOrgUnitsQuery"/> defaults to; a facility with more
    /// departments than this is not a picker, it is a search, and that is a different screen.</summary>
    private const int DepartmentPageSize = 50;

    public async Task<Result<SchedulingOptionsDto>> Handle(
        EssListSchedulingOptionsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<SchedulingOptionsDto>(employeeResult.FirstError);

        var facilityId = await dbContext.Positions.AsNoTracking()
            .Where(p => p.Id == employeeResult.Value.CurrentPositionId)
            .Select(p => (Guid?)p.FacilityId)
            .FirstOrDefaultAsync(cancellationToken);

        if (facilityId is not { } facility)
        {
            return Result.Failure<SchedulingOptionsDto>(Error.NotFound(
                "Ess.NoFacility", "Your position is not attached to a facility."));
        }

        var shifts = await new ListShiftsQueryHandler(dbContext)
            .Handle(new ListShiftsQuery(facility), cancellationToken);

        if (shifts.IsFailure)
            return Result.Failure<SchedulingOptionsDto>(shifts.FirstError);

        var departments = await new ListOrgUnitsQueryHandler(dbContext)
            .Handle(new ListOrgUnitsQuery(facility, PageSize: DepartmentPageSize), cancellationToken);

        if (departments.IsFailure)
            return Result.Failure<SchedulingOptionsDto>(departments.FirstError);

        return Result.Success(new SchedulingOptionsDto(shifts.Value, departments.Value.Items));
    }
}
