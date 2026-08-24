using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.ReinstatePrivilege;

public sealed class ReinstatePrivilegeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ReinstatePrivilegeCommand, Result>
{
    public async Task<Result> Handle(ReinstatePrivilegeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PrivilegeHistory>();
        var grant = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (grant is null)
            return Result.Failure(Error.NotFound("PrivilegeHistory.NotFound", $"Privilege grant '{request.Id}' was not found."));

        if (grant.Status != PrivilegeGrantStatus.Suspended)
            return Result.Failure(Error.Conflict("PrivilegeHistory.NotSuspended", "Only a suspended privilege can be reinstated."));

        grant.Reinstate();
        repository.Update(grant);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
