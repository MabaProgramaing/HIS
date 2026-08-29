using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.ReviseRecordRetentionPolicy;

public sealed class ReviseRecordRetentionPolicyCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReviseRecordRetentionPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReviseRecordRetentionPolicyCommand request, CancellationToken cancellationToken)
    {
        var previousPolicy = await unitOfWork.Repository<RecordRetentionPolicy>().GetByIdAsync(request.PreviousPolicyId, cancellationToken);
        if (previousPolicy is null)
            return Result.Failure<Guid>(Error.NotFound("RecordRetentionPolicy.NotFound", $"Retention policy '{request.PreviousPolicyId}' was not found."));

        if (request.EffectiveFrom < DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date))
            return Result.Failure<Guid>(Error.Validation("RecordRetentionPolicy.EffectiveDateMustBeProspective", "A revised policy's effective date cannot be in the past."));

        var revision = RecordRetentionPolicy.Create(previousPolicy.Category, previousPolicy.FacilityId, request.EffectiveFrom, request.RetentionYears);
        await unitOfWork.Repository<RecordRetentionPolicy>().AddAsync(revision, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(revision.Id);
    }
}
