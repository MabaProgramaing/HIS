using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.Auth.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.DisableMfa;

public sealed class DisableMfaCommandHandler(
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    IPasswordHasher passwordHasher,
    IAuditService auditService)
    : IRequestHandler<DisableMfaCommand, Result>
{
    public async Task<Result> Handle(DisableMfaCommand request, CancellationToken cancellationToken)
    {
        var userRepository = unitOfWork.Repository<AppUser>();

        var user = await userRepository.FirstOrDefaultAsync(
            new AppUserByIdSpec(currentUser.UserId!.Value, tracked: true), cancellationToken);

        if (user is null)
            return Result.Failure(Error.NotFound("AppUser.NotFound", "Current user was not found."));

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
            return Result.Failure(Error.Unauthorized("Auth.InvalidCredentials", "Current password is incorrect."));

        var codes = await unitOfWork.Repository<MfaRecoveryCode>().ListAsync(
            new UnusedMfaRecoveryCodesByUserSpec(user.Id), cancellationToken);

        foreach (var code in codes)
            await unitOfWork.Repository<MfaRecoveryCode>().SoftDeleteAsync(code.Id, cancellationToken);

        user.DisableMfa();
        userRepository.Update(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.MfaDisabled, AuditResults.Success,
            actorUserId: user.Id, actorUsername: user.Username, cancellationToken: cancellationToken);

        return Result.Success();
    }
}
