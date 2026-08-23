using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Identity.Auth;

public sealed class AuthTokenIssuer(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IJwtTokenService jwtTokenService,
    IUserAgentParser userAgentParser,
    ISessionSecurityPolicy sessionSecurityPolicy)
    : IAuthTokenIssuer
{
    public async Task<AuthTokensDto> IssueNewSessionAsync(AppUser user, NewSessionContext context, CancellationToken cancellationToken = default)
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
        var device = userAgentParser.Parse(context.UserAgent);

        // Session.Id is the source of the shared identifier -- assigned here (a normal sortable
        // Guid.CreateVersion7(), same as every other entity) and then threaded into RefreshToken as
        // FamilyId, rather than the other way around.
        var session = Session.Create(
            user.Id,
            context.ClientIp,
            context.UserAgent,
            device.Browser,
            device.BrowserVersion,
            device.OperatingSystem,
            device.OperatingSystemVersion,
            device.DeviceType,
            sessionSecurityPolicy.AbsoluteTimeout,
            context.AuthenticationMethod,
            context.MfaCompleted);

        await unitOfWork.Repository<Session>().AddAsync(session, cancellationToken);

        var accessToken = jwtTokenService.GenerateAccessToken(user, session.Id, permissionCodes);
        var rawRefreshToken = jwtTokenService.GenerateRefreshToken();
        var refreshTokenExpiresAt = DateTimeOffset.UtcNow.Add(jwtTokenService.RefreshTokenLifetime);

        var refreshToken = RefreshToken.Create(
            user.Id,
            jwtTokenService.HashRefreshToken(rawRefreshToken),
            refreshTokenExpiresAt,
            context.ClientIp,
            session.Id);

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
