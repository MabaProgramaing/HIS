using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.CreateRosterRequirement;

public sealed class CreateRosterRequirementCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateRosterRequirementCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRosterRequirementCommand request, CancellationToken cancellationToken)
    {
        var orgUnitExists = await unitOfWork.Repository<OrgUnit>().GetByIdAsync(request.OrgUnitId, cancellationToken) is not null;

        if (!orgUnitExists)
            return Result.Failure<Guid>(Error.Validation("RosterRequirement.InvalidOrgUnit", "The specified org unit does not exist."));

        var shiftExists = await unitOfWork.Repository<Shift>().GetByIdAsync(request.ShiftId, cancellationToken) is not null;

        if (!shiftExists)
            return Result.Failure<Guid>(Error.Validation("RosterRequirement.InvalidShift", "The specified shift does not exist."));

        var jobExists = await unitOfWork.Repository<Job>().GetByIdAsync(request.JobId, cancellationToken) is not null;

        if (!jobExists)
            return Result.Failure<Guid>(Error.Validation("RosterRequirement.InvalidJob", "The specified job does not exist."));

        var requirement = RosterRequirement.Create(
            request.OrgUnitId, request.ShiftId, request.JobId, request.DayOfWeek, request.MinimumCount, request.MinimumJobGradeLevel);

        await unitOfWork.Repository<RosterRequirement>().AddAsync(requirement, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(requirement.Id);
    }
}
