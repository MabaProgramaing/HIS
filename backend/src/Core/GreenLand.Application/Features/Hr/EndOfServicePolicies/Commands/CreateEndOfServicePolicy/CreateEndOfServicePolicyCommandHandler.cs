using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.CreateEndOfServicePolicy;

public sealed class CreateEndOfServicePolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateEndOfServicePolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateEndOfServicePolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is not null)
        {
            var facilityExists = await dbContext.Facilities.AsNoTracking()
                .AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

            if (!facilityExists)
                return Result.Failure<Guid>(Error.Validation("EndOfServicePolicy.InvalidFacility", "The specified facility does not exist."));
        }

        var duplicateExists = await dbContext.EndOfServicePolicies.AsNoTracking()
            .AnyAsync(p => p.FacilityId == request.FacilityId && p.IsActive, cancellationToken);

        if (duplicateExists)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "EndOfServicePolicy.AlreadyExists",
                request.FacilityId is null
                    ? "An active company-wide end-of-service policy already exists."
                    : "An active end-of-service policy already exists for this facility."));
        }

        var policy = EndOfServicePolicy.Create(request.FacilityId, request.EffectiveFrom, request.DaysPerYear);

        await unitOfWork.Repository<EndOfServicePolicy>().AddAsync(policy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(policy.Id);
    }
}
