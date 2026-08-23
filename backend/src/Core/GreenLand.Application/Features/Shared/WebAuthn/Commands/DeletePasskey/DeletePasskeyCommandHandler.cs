using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.WebAuthn.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.DeletePasskey;

public sealed class DeletePasskeyCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<DeletePasskeyCommand, Result>
{
    public async Task<Result> Handle(DeletePasskeyCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;
        var repository = unitOfWork.Repository<WebAuthnCredential>();

        var credential = await repository.FirstOrDefaultAsync(new WebAuthnCredentialByIdSpec(request.Id, tracked: true), cancellationToken);

        if (credential is null || credential.AppUserId != userId)
            return Result.Failure(Error.NotFound("Passkey.NotFound", "This passkey was not found."));

        await repository.SoftDeleteAsync(credential.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.PasskeyDeleted, AuditResults.Success,
            actorUserId: userId, actorUsername: currentUser.Username,
            metadata: $"{{\"nickname\":\"{credential.Nickname}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
