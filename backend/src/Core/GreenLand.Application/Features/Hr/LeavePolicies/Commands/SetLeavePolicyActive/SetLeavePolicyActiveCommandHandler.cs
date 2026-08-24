using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeavePolicies.Commands.SetLeavePolicyActive;

public sealed class SetLeavePolicyActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetLeavePolicyActiveCommand, Result>
{
    public async Task<Result> Handle(SetLeavePolicyActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeavePolicy>();
        var policy = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (policy is null)
            return Result.Failure(Error.NotFound("LeavePolicy.NotFound", $"Leave policy '{request.Id}' was not found."));

        if (request.IsActive)
            policy.Activate();
        else
            policy.Deactivate();

        repository.Update(policy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
