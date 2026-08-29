using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.ReviseEndOfServicePolicy;

public sealed class ReviseEndOfServicePolicyCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReviseEndOfServicePolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReviseEndOfServicePolicyCommand request, CancellationToken cancellationToken)
    {
        var previousPolicy = await unitOfWork.Repository<EndOfServicePolicy>().GetByIdAsync(request.PreviousPolicyId, cancellationToken);

        if (previousPolicy is null)
            return Result.Failure<Guid>(Error.NotFound("EndOfServicePolicy.NotFound", $"End-of-service policy '{request.PreviousPolicyId}' was not found."));

        if (request.EffectiveFrom < DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date))
            return Result.Failure<Guid>(Error.Validation("EndOfServicePolicy.EffectiveDateMustBeProspective", "A revised policy's effective date cannot be in the past."));

        var revision = EndOfServicePolicy.Create(previousPolicy.FacilityId, request.EffectiveFrom, request.DaysPerYear);

        await unitOfWork.Repository<EndOfServicePolicy>().AddAsync(revision, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(revision.Id);
    }
}
