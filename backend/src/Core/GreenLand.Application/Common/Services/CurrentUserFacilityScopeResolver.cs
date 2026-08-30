using GreenLand.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Services;

public sealed class CurrentUserFacilityScopeResolver(
    ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : ICurrentUserFacilityScopeResolver
{
    public const string CrossFacilityPermissionCode = "hr:reports:cross-facility:read";

    public async Task<Guid?> ResolveRestrictedFacilityIdAsync(CancellationToken cancellationToken)
    {
        if (currentUser.HasPermission(CrossFacilityPermissionCode))
            return null;

        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return null;

        var facilityId = await dbContext.Positions.AsNoTracking()
            .Where(p => p.Id == employeeResult.Value.CurrentPositionId)
            .Select(p => (Guid?)p.FacilityId)
            .FirstOrDefaultAsync(cancellationToken);

        return facilityId;
    }
}
