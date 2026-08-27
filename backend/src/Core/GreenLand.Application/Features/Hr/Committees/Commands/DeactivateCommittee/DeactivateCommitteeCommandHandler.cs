using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Committees.Commands.DeactivateCommittee;

/// <summary>Deactivates a committee rather than deleting it, matching this codebase's established
/// deactivate-don't-delete convention -- its meetings and recorded decisions remain a real, queryable
/// history.</summary>
public sealed class DeactivateCommitteeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<DeactivateCommitteeCommand, Result>
{
    public async Task<Result> Handle(DeactivateCommitteeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Committee>();
        var committee = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (committee is null)
            return Result.Failure(Error.NotFound("Committee.NotFound", $"Committee '{request.Id}' was not found."));

        if (!committee.IsActive)
            return Result.Failure(Error.Conflict("Committee.AlreadyInactive", "This committee is already inactive."));

        committee.Deactivate();
        repository.Update(committee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
