using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Commands.RenewWorkAuthorization;

/// <summary>Mirrors RenewCredentialCommandHandler's version/supersede pattern -- the prior row's own
/// status becomes <see cref="WorkAuthorizationStatus.Renewed"/> (an honest record of what happened to
/// it) while the new row lands as the active, current-version replacement.</summary>
public sealed class RenewWorkAuthorizationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RenewWorkAuthorizationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RenewWorkAuthorizationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WorkAuthorization>();

        var prior = await repository.GetByIdAsync(request.WorkAuthorizationId, cancellationToken);

        if (prior is null)
            return Result.Failure<Guid>(Error.NotFound("WorkAuthorization.NotFound", $"Work authorization '{request.WorkAuthorizationId}' was not found."));

        if (!prior.IsCurrentVersion)
            return Result.Failure<Guid>(Error.Conflict("WorkAuthorization.NotCurrentVersion", "Only the current version of a work authorization can be renewed."));

        if (prior.Status is not (WorkAuthorizationStatus.Active or WorkAuthorizationStatus.Expired))
            return Result.Failure<Guid>(Error.Conflict("WorkAuthorization.CannotRenew", "Only an active or expired work authorization can be renewed."));

        var renewed = WorkAuthorization.Create(
            prior.EmployeeId, request.AuthorizationType, request.DocumentNumber, request.IssuingAuthority,
            request.SponsorName, request.IssueDate, request.ExpirationDate, request.Notes,
            prior.Version + 1, prior.Id);

        await repository.AddAsync(renewed, cancellationToken);

        prior.MarkRenewed();
        repository.Update(prior);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(renewed.Id);
    }
}
