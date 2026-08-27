using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.SetEndOfServicePolicyActive;

public sealed class SetEndOfServicePolicyActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetEndOfServicePolicyActiveCommand, Result>
{
    public async Task<Result> Handle(SetEndOfServicePolicyActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EndOfServicePolicy>();

        var policy = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (policy is null)
            return Result.Failure(Error.NotFound("EndOfServicePolicy.NotFound", $"End-of-service policy '{request.Id}' was not found."));

        if (request.IsActive)
            policy.Activate();
        else
            policy.Deactivate();

        repository.Update(policy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
