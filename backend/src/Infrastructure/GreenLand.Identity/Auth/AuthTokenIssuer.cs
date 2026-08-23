using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Identity.Auth;

public sealed class AuthTokenIssuer(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IJwtTokenService jwtTokenService)
    : IAuthTokenIssuer
{
    public async Task<AuthTokensDto> IssueNewSessionAsync(AppUser user, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var permissionCodes = await dbContext.AppUsers
            .AsNoTracking()
            .Where(u => u.Id == user.Id)
            .SelectMany(u => u.Roles)
            .SelectMany(r => r.Permissions)
            .Select(p => p.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        var moduleAccess = AppUser.ExtractModuleCodes(permissionCodes);
        var accessToken = jwtTokenService.GenerateAccessToken(user, permissionCodes);
        var rawRefreshToken = jwtTokenService.GenerateRefreshToken();
        var refreshTokenExpiresAt = DateTimeOffset.UtcNow.Add(jwtTokenService.RefreshTokenLifetime);

        var refreshToken = RefreshToken.Create(
            user.Id,
            jwtTokenService.HashRefreshToken(rawRefreshToken),
            refreshTokenExpiresAt,
            ipAddress);

        await unitOfWork.Repository<RefreshToken>().AddAsync(refreshToken, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new AuthTokensDto(
            user.Id,
            user.Username,
            moduleAccess,
            accessToken.Token,
            accessToken.ExpiresAt,
            rawRefreshToken,
            refreshTokenExpiresAt);
    }
}
