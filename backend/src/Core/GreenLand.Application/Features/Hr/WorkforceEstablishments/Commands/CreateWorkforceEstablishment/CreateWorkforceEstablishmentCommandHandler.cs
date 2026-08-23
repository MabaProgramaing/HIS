using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Commands.CreateWorkforceEstablishment;

public sealed class CreateWorkforceEstablishmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateWorkforceEstablishmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkforceEstablishmentCommand request, CancellationToken cancellationToken)
    {
        var facilityExists = await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

        if (!facilityExists)
            return Result.Failure<Guid>(Error.Validation("WorkforceEstablishment.InvalidFacility", "The specified facility does not exist."));

        var orgUnitInFacility = await dbContext.OrgUnits.AsNoTracking()
            .AnyAsync(u => u.Id == request.OrgUnitId && u.FacilityId == request.FacilityId, cancellationToken);

        if (!orgUnitInFacility)
            return Result.Failure<Guid>(Error.Validation("WorkforceEstablishment.InvalidOrgUnit", "The specified org unit does not exist in this facility."));

        var jobExists = await dbContext.Jobs.AsNoTracking().AnyAsync(j => j.Id == request.JobId, cancellationToken);

        if (!jobExists)
            return Result.Failure<Guid>(Error.Validation("WorkforceEstablishment.InvalidJob", "The specified job does not exist."));

        var establishment = WorkforceEstablishment.Create(
            request.FacilityId, request.OrgUnitId, request.JobId, request.ApprovedHeadcount,
            request.EffectiveFrom, request.BudgetedSalaryTotal, request.EffectiveTo);

        var repository = unitOfWork.Repository<WorkforceEstablishment>();
        await repository.AddAsync(establishment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(establishment.Id);
    }
}
