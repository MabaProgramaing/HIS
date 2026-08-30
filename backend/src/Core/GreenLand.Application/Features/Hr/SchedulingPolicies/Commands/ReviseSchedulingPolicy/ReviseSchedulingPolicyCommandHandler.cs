using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.ReviseSchedulingPolicy;

public sealed class ReviseSchedulingPolicyCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReviseSchedulingPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReviseSchedulingPolicyCommand request, CancellationToken cancellationToken)
    {
        var previousPolicy = await unitOfWork.Repository<SchedulingPolicy>().GetByIdAsync(request.PreviousPolicyId, cancellationToken);

        if (previousPolicy is null)
            return Result.Failure<Guid>(Error.NotFound("SchedulingPolicy.NotFound", $"Scheduling policy '{request.PreviousPolicyId}' was not found."));

        if (request.EffectiveFrom < DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date))
            return Result.Failure<Guid>(Error.Validation("SchedulingPolicy.EffectiveDateMustBeProspective", "A revised policy's effective date cannot be in the past."));

        var revision = SchedulingPolicy.Create(previousPolicy.FacilityId, request.EffectiveFrom, request.MinimumRestHours, request.MaxConsecutiveDays);

        await unitOfWork.Repository<SchedulingPolicy>().AddAsync(revision, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(revision.Id);
    }
}
