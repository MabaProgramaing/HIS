using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.SetRecordRetentionPolicyActive;

public sealed class SetRecordRetentionPolicyActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetRecordRetentionPolicyActiveCommand, Result>
{
    public async Task<Result> Handle(SetRecordRetentionPolicyActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RecordRetentionPolicy>();

        var policy = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (policy is null)
            return Result.Failure(Error.NotFound("RecordRetentionPolicy.NotFound", $"Retention policy '{request.Id}' was not found."));

        if (request.IsActive)
            policy.Activate();
        else
            policy.Deactivate();

        repository.Update(policy);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
