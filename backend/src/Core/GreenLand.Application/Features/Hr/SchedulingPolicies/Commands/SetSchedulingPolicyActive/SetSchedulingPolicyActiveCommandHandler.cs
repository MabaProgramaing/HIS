using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.SetSchedulingPolicyActive;

public sealed class SetSchedulingPolicyActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetSchedulingPolicyActiveCommand, Result>
{
    public async Task<Result> Handle(SetSchedulingPolicyActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SchedulingPolicy>();

        var policy = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (policy is null)
            return Result.Failure(Error.NotFound("SchedulingPolicy.NotFound", $"Scheduling policy '{request.Id}' was not found."));

        if (request.IsActive)
            policy.Activate();
        else
            policy.Deactivate();

        repository.Update(policy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
