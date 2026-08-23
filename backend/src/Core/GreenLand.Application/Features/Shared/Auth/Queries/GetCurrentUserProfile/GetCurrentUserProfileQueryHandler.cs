using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Auth.Queries.GetCurrentUserProfile;

public sealed class GetCurrentUserProfileQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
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

        return dto is null
            ? Result.Failure<CurrentUserProfileDto>(Error.NotFound("AppUser.NotFound", "Current user was not found."))
            : Result.Success(dto);
    }
}
