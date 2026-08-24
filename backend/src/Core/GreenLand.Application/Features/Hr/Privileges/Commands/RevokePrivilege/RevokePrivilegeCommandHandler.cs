using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.RevokePrivilege;

public sealed class RevokePrivilegeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RevokePrivilegeCommand, Result>
{
    public async Task<Result> Handle(RevokePrivilegeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PrivilegeHistory>();
        var grant = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (grant is null)
            return Result.Failure(Error.NotFound("PrivilegeHistory.NotFound", $"Privilege grant '{request.Id}' was not found."));

        if (grant.Status is PrivilegeGrantStatus.Revoked or PrivilegeGrantStatus.Expired)
            return Result.Failure(Error.Conflict("PrivilegeHistory.AlreadyClosed", "This privilege grant is already closed out."));

        grant.Revoke(request.RevokedOn);
        repository.Update(grant);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
