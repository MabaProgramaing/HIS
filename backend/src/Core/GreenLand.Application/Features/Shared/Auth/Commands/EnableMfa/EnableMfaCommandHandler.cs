using System.Security.Cryptography;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.Auth.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.EnableMfa;

public sealed class EnableMfaCommandHandler(
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    ITotpService totpService,
    IAuditService auditService)
    : IRequestHandler<EnableMfaCommand, Result<EnableMfaResultDto>>
{
    private const int RecoveryCodeCount = 10;
    private const string RecoveryCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I/L — hard to misread

    public async Task<Result<EnableMfaResultDto>> Handle(EnableMfaCommand request, CancellationToken cancellationToken)
    {
        var userRepository = unitOfWork.Repository<AppUser>();

        var user = await userRepository.FirstOrDefaultAsync(
            new AppUserByIdSpec(currentUser.UserId!.Value, tracked: true), cancellationToken);

        if (user is null || string.IsNullOrWhiteSpace(user.TotpSecret))
            return Result.Failure<EnableMfaResultDto>(Error.Failure("Auth.MfaSetupNotStarted", "Call MFA setup before enabling it."));

        if (!totpService.ValidateCode(user.TotpSecret, request.Code))
            return Result.Failure<EnableMfaResultDto>(Error.Unauthorized("Auth.InvalidMfaCode", "The verification code is invalid."));

        // Invalidate any codes left over from a prior enrollment before issuing a fresh batch.
        var staleCodes = await unitOfWork.Repository<MfaRecoveryCode>().ListAsync(
            new UnusedMfaRecoveryCodesByUserSpec(user.Id), cancellationToken);

        foreach (var stale in staleCodes)
            await unitOfWork.Repository<MfaRecoveryCode>().SoftDeleteAsync(stale.Id, cancellationToken);

        var plainRecoveryCodes = Enumerable.Range(0, RecoveryCodeCount).Select(_ => GenerateRecoveryCode()).ToList();

        foreach (var plainCode in plainRecoveryCodes)
        {
            var recoveryCode = MfaRecoveryCode.Create(user.Id, RecoveryCodeHasher.Hash(plainCode));
            await unitOfWork.Repository<MfaRecoveryCode>().AddAsync(recoveryCode, cancellationToken);
        }

        user.EnableMfa();
        userRepository.Update(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.MfaEnabled, AuditResults.Success,
            actorUserId: user.Id, actorUsername: user.Username, cancellationToken: cancellationToken);

        return Result.Success(new EnableMfaResultDto(plainRecoveryCodes));
    }

    private static string GenerateRecoveryCode()
    {
        Span<char> chars = stackalloc char[8];

        for (var i = 0; i < chars.Length; i++)
            chars[i] = RecoveryCodeAlphabet[RandomNumberGenerator.GetInt32(RecoveryCodeAlphabet.Length)];

        return $"{new string(chars[..4])}-{new string(chars[4..])}";
    }
}
