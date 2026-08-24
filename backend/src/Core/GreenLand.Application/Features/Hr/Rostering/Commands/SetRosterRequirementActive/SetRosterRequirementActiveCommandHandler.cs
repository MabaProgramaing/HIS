using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.SetRosterRequirementActive;

public sealed class SetRosterRequirementActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetRosterRequirementActiveCommand, Result>
{
    public async Task<Result> Handle(SetRosterRequirementActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RosterRequirement>();
        var requirement = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (requirement is null)
            return Result.Failure(Error.NotFound("RosterRequirement.NotFound", $"Roster requirement '{request.Id}' was not found."));

        if (request.IsActive)
            requirement.Activate();
        else
            requirement.Deactivate();

        repository.Update(requirement);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
