using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.CreateSchedulingPolicy;

public sealed class CreateSchedulingPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSchedulingPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSchedulingPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is not null)
        {
            var facilityExists = await dbContext.Facilities.AsNoTracking()
                .AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

            if (!facilityExists)
                return Result.Failure<Guid>(Error.Validation("SchedulingPolicy.InvalidFacility", "The specified facility does not exist."));
        }

        var duplicateExists = await dbContext.SchedulingPolicies.AsNoTracking()
            .AnyAsync(p => p.FacilityId == request.FacilityId && p.IsActive, cancellationToken);

        if (duplicateExists)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "SchedulingPolicy.AlreadyExists",
                request.FacilityId is null
                    ? "An active company-wide scheduling policy already exists."
                    : "An active scheduling policy already exists for this facility."));
        }

        var policy = SchedulingPolicy.Create(request.FacilityId, request.EffectiveFrom, request.MinimumRestHours, request.MaxConsecutiveDays);

        await unitOfWork.Repository<SchedulingPolicy>().AddAsync(policy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(policy.Id);
    }
}
