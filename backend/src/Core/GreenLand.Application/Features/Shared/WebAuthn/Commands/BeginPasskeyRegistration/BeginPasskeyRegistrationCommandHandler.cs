using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.WebAuthn.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.BeginPasskeyRegistration;

public sealed class BeginPasskeyRegistrationCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, ICacheService cacheService, IWebAuthnService webAuthnService)
    : IRequestHandler<BeginPasskeyRegistrationCommand, Result<string>>
{
    private static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);

    public async Task<Result<string>> Handle(BeginPasskeyRegistrationCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;

        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(new AppUserByIdSpec(userId), cancellationToken);

        if (user is null)
            return Result.Failure<string>(Error.NotFound("AppUser.NotFound", "Current user was not found."));

        var existingCredentials = await unitOfWork.Repository<WebAuthnCredential>()
            .ListAsync(new WebAuthnCredentialsByUserIdSpec(userId), cancellationToken);

        var optionsJson = webAuthnService.BeginRegistration(
            userId, user.Username, user.Name.FullName, existingCredentials.Select(c => c.CredentialId).ToList());

        await cacheService.SetAsync(CacheKeys.PasskeyRegistration(userId), optionsJson, ChallengeLifetime, cancellationToken);

        return Result.Success(optionsJson);
    }
}
