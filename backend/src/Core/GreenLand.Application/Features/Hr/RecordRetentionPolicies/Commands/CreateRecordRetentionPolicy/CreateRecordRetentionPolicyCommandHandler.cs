using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.CreateRecordRetentionPolicy;

public sealed class CreateRecordRetentionPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateRecordRetentionPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRecordRetentionPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is not null)
        {
            var facilityExists = await dbContext.Facilities.AsNoTracking()
                .AnyAsync(f => f.Id == request.FacilityId, cancellationToken);
            if (!facilityExists)
                return Result.Failure<Guid>(Error.Validation("RecordRetentionPolicy.InvalidFacility", "The specified facility does not exist."));
        }

        var duplicateExists = await dbContext.RecordRetentionPolicies.AsNoTracking()
            .AnyAsync(p => p.Category == request.Category && p.FacilityId == request.FacilityId && p.IsActive, cancellationToken);

        if (duplicateExists)
        {
            return Result.Failure<Guid>(Error.Conflict("RecordRetentionPolicy.AlreadyExists",
                request.FacilityId is null
                    ? $"An active company-wide retention policy already exists for {request.Category}."
                    : $"An active retention policy already exists for {request.Category} at this facility."));
        }

        var policy = RecordRetentionPolicy.Create(request.Category, request.FacilityId, request.EffectiveFrom, request.RetentionYears);
        await unitOfWork.Repository<RecordRetentionPolicy>().AddAsync(policy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(policy.Id);
    }
}
