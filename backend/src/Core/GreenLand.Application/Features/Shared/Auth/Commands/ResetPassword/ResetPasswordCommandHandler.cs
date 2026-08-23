using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.Auth.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.ResetPassword;

public sealed class ResetPasswordCommandHandler(
    IUnitOfWork unitOfWork, ICacheService cacheService, IPasswordHasher passwordHasher, IAuditService auditService)
    : IRequestHandler<ResetPasswordCommand, Result>
{
    private static readonly Error InvalidTokenError =
        Error.Unauthorized("Auth.InvalidResetToken", "This password reset link is invalid or has expired.");

    public async Task<Result> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.PasswordReset(request.Token);
        var userId = await cacheService.GetAsync<Guid?>(cacheKey, cancellationToken);

        if (userId is null)
            return Result.Failure(InvalidTokenError);

        var userRepository = unitOfWork.Repository<AppUser>();

        var user = await userRepository.FirstOrDefaultAsync(new AppUserByIdSpec(userId.Value, tracked: true), cancellationToken);

        if (user is null || !user.IsActive)
            return Result.Failure(InvalidTokenError);

        await cacheService.RemoveAsync(cacheKey, cancellationToken);

        user.ChangePassword(passwordHasher.Hash(request.NewPassword));
        userRepository.Update(user);

        // A password reset is a "someone may have taken over this account" moment -- anything
        // already logged in under the old credential shouldn't be trusted to keep going.
        var tokenRepository = unitOfWork.Repository<RefreshToken>();
        var activeTokens = await tokenRepository.ListAsync(new ActiveRefreshTokensByUserSpec(user.Id), cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke();
            tokenRepository.Update(token);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.PasswordResetCompleted, AuditResults.Success,
            actorUserId: user.Id, actorUsername: user.Username, cancellationToken: cancellationToken);

        return Result.Success();
    }
}
