using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Auth.Queries.GetCurrentUserProfile;

public sealed class GetCurrentUserProfileQueryHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, ICurrentUserFacilityScopeResolver facilityScope)
    : IRequestHandler<GetCurrentUserProfileQuery, Result<CurrentUserProfileDto>>
{
    public async Task<Result<CurrentUserProfileDto>> Handle(GetCurrentUserProfileQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<CurrentUserProfileDto>(Error.Unauthorized("Auth.Unauthenticated", "Authentication is required."));

        var dto = await dbContext.AppUsers
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new CurrentUserProfileDto(u.Id, u.Username, u.IsMfaEnabled, u.Roles.Select(r => r.Name).ToList()))
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<CurrentUserProfileDto>(Error.NotFound("AppUser.NotFound", "Current user was not found."));

        if (await facilityScope.ResolveHomeFacilityIdAsync(cancellationToken) is { } facilityId)
        {
            var facility = await dbContext.Facilities.AsNoTracking()
                .Where(f => f.Id == facilityId)
                .Select(f => new { f.Name, f.ArabicName })
                .FirstOrDefaultAsync(cancellationToken);

            dto = dto with { FacilityId = facilityId, FacilityName = facility?.Name, FacilityArabicName = facility?.ArabicName };
        }

        return Result.Success(dto);
    }
}
