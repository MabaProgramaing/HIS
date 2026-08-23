using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>The real AuthTokenIssuer (permission projection + refresh-token persistence) lives in GreenLand.Identity and was verified live; these tests only need to confirm the caller reaches "issue a session" for the right user.</summary>
public sealed class FakeAuthTokenIssuer : IAuthTokenIssuer
{
    public List<Guid> IssuedForUserIds { get; } = [];

    public Task<AuthTokensDto> IssueNewSessionAsync(AppUser user, NewSessionContext context, CancellationToken cancellationToken = default)
    {
        IssuedForUserIds.Add(user.Id);

        return Task.FromResult(new AuthTokensDto(
            user.Id,
            user.Username,
            ["shell"],
            $"access-token-for-{user.Id}",
            DateTimeOffset.UtcNow.AddMinutes(15),
            $"refresh-{Guid.NewGuid()}",
            DateTimeOffset.UtcNow.AddDays(7)));
    }
}
