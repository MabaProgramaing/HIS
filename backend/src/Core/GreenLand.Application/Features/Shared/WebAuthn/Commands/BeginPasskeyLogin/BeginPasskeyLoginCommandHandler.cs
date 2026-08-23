using System.Security.Cryptography;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.WebAuthn.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.BeginPasskeyLogin;

public sealed class BeginPasskeyLoginCommandHandler(IUnitOfWork unitOfWork, ICacheService cacheService, IWebAuthnService webAuthnService)
    : IRequestHandler<BeginPasskeyLoginCommand, Result<BeginPasskeyLoginResultDto>>
{
    private static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);

    // Same error for "no such user" and "user has no passkeys" -- distinguishing them would let a
    // caller enumerate valid usernames, exactly what LoginCommandHandler already avoids for passwords.
    private static readonly Error NoPasskeysError =
        Error.Unauthorized("WebAuthn.NoPasskeys", "No passkey is registered for this account.");

    public async Task<Result<BeginPasskeyLoginResultDto>> Handle(BeginPasskeyLoginCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(
            new AppUserByUsernameSpec(request.Username), cancellationToken);

        if (user is null || !user.IsActive)
            return Result.Failure<BeginPasskeyLoginResultDto>(NoPasskeysError);

        var credentials = await unitOfWork.Repository<WebAuthnCredential>()
            .ListAsync(new WebAuthnCredentialsByUserIdSpec(user.Id), cancellationToken);

        if (credentials.Count == 0)
            return Result.Failure<BeginPasskeyLoginResultDto>(NoPasskeysError);

        var optionsJson = webAuthnService.BeginAssertion(credentials.Select(c => c.CredentialId).ToList());

        var challengeToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await cacheService.SetAsync(
            CacheKeys.PasskeyLogin(challengeToken), new PasskeyLoginChallenge(user.Id, optionsJson), ChallengeLifetime, cancellationToken);

        return Result.Success(new BeginPasskeyLoginResultDto(challengeToken, optionsJson));
    }
}
