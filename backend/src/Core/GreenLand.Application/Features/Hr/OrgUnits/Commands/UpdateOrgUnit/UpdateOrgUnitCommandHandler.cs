using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.UpdateOrgUnit;

public sealed class UpdateOrgUnitCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateOrgUnitCommand, Result>
{
    public async Task<Result> Handle(UpdateOrgUnitCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OrgUnit>();

        var orgUnit = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (orgUnit is null)
            return Result.Failure(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.Id}' was not found."));

        if (request.CostCenterId is not null)
        {
            var costCenterInFacility = await dbContext.CostCenters.AsNoTracking()
                .AnyAsync(c => c.Id == request.CostCenterId && c.FacilityId == orgUnit.FacilityId, cancellationToken);

            if (!costCenterInFacility)
                return Result.Failure(Error.Validation("OrgUnit.InvalidCostCenter", "The specified cost center does not exist in this facility."));
        }

        orgUnit.Update(request.Name, request.Type, request.CostCenterId, request.ArabicName);

        repository.Update(orgUnit);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
