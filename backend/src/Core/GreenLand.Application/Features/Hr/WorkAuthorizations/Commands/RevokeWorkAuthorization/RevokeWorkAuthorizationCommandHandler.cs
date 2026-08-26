using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Commands.RevokeWorkAuthorization;

public sealed class RevokeWorkAuthorizationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RevokeWorkAuthorizationCommand, Result>
{
    public async Task<Result> Handle(RevokeWorkAuthorizationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WorkAuthorization>();
        var workAuthorization = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (workAuthorization is null)
            return Result.Failure(Error.NotFound("WorkAuthorization.NotFound", $"Work authorization '{request.Id}' was not found."));

        if (workAuthorization.Status is WorkAuthorizationStatus.Revoked)
            return Result.Failure(Error.Conflict("WorkAuthorization.AlreadyRevoked", "This work authorization is already revoked."));

        workAuthorization.Revoke();
        repository.Update(workAuthorization);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
