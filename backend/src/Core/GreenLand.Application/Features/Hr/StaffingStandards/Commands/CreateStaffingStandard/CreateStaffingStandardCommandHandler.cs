using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Commands.CreateStaffingStandard;

public sealed class CreateStaffingStandardCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateStaffingStandardCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateStaffingStandardCommand request, CancellationToken cancellationToken)
    {
        var orgUnitExists = await dbContext.OrgUnits.AsNoTracking().AnyAsync(u => u.Id == request.OrgUnitId, cancellationToken);

        if (!orgUnitExists)
            return Result.Failure<Guid>(Error.Validation("StaffingStandard.InvalidOrgUnit", "The specified org unit does not exist."));

        var jobExists = await dbContext.Jobs.AsNoTracking().AnyAsync(j => j.Id == request.JobId, cancellationToken);

        if (!jobExists)
            return Result.Failure<Guid>(Error.Validation("StaffingStandard.InvalidJob", "The specified job does not exist."));

        var standard = StaffingStandard.Create(
            request.OrgUnitId, request.JobId, request.MetricType, request.WorkloadUnitsPerStaff,
            request.EffectiveFrom, request.EffectiveTo);

        var repository = unitOfWork.Repository<StaffingStandard>();
        await repository.AddAsync(standard, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(standard.Id);
    }
}
