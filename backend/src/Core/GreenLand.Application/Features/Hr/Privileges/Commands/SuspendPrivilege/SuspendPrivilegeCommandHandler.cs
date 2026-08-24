using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.SuspendPrivilege;

public sealed class SuspendPrivilegeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SuspendPrivilegeCommand, Result>
{
    public async Task<Result> Handle(SuspendPrivilegeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PrivilegeHistory>();
        var grant = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (grant is null)
            return Result.Failure(Error.NotFound("PrivilegeHistory.NotFound", $"Privilege grant '{request.Id}' was not found."));

        if (grant.Status != PrivilegeGrantStatus.Active)
            return Result.Failure(Error.Conflict("PrivilegeHistory.NotActive", "Only an active privilege can be suspended."));

        grant.Suspend();
        repository.Update(grant);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
