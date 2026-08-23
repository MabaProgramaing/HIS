using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.SetupMfa;

public sealed class SetupMfaCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, ITotpService totpService)
    : IRequestHandler<SetupMfaCommand, Result<SetupMfaResultDto>>
{
    public async Task<Result<SetupMfaResultDto>> Handle(SetupMfaCommand request, CancellationToken cancellationToken)
    {
        var userRepository = unitOfWork.Repository<AppUser>();

        var user = await userRepository.FirstOrDefaultAsync(
            new AppUserByIdSpec(currentUser.UserId!.Value, tracked: true), cancellationToken);

        if (user is null)
            return Result.Failure<SetupMfaResultDto>(Error.NotFound("AppUser.NotFound", "Current user was not found."));

        var secret = totpService.GenerateSecret();
        user.BeginMfaSetup(secret);
        userRepository.Update(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var provisioningUri = totpService.GenerateProvisioningUri(secret, user.Username);

        return Result.Success(new SetupMfaResultDto(secret, provisioningUri));
    }
}
