using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OrgUnits.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.CreateOrgUnit;

public sealed class CreateOrgUnitCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateOrgUnitCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOrgUnitCommand request, CancellationToken cancellationToken)
    {
        var facilityExists = await dbContext.Facilities.AsNoTracking()
            .AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

        if (!facilityExists)
            return Result.Failure<Guid>(Error.Validation("OrgUnit.InvalidFacility", "The specified facility does not exist."));

        if (request.ParentId is not null)
        {
            var parentInFacility = await dbContext.OrgUnits.AsNoTracking()
                .AnyAsync(u => u.Id == request.ParentId && u.FacilityId == request.FacilityId, cancellationToken);

            if (!parentInFacility)
                return Result.Failure<Guid>(Error.Validation("OrgUnit.InvalidParent", "The specified parent org unit does not exist in this facility."));
        }

        if (request.CostCenterId is not null)
        {
            var costCenterInFacility = await dbContext.CostCenters.AsNoTracking()
                .AnyAsync(c => c.Id == request.CostCenterId && c.FacilityId == request.FacilityId, cancellationToken);

            if (!costCenterInFacility)
                return Result.Failure<Guid>(Error.Validation("OrgUnit.InvalidCostCenter", "The specified cost center does not exist in this facility."));
        }

        var repository = unitOfWork.Repository<OrgUnit>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new OrgUnitByFacilityAndCodeSpec(request.FacilityId, code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("OrgUnit.CodeTaken", $"Org unit code '{code}' is already in use in this facility."));

        var orgUnit = OrgUnit.Create(
            request.FacilityId, request.Code, request.Name, request.Type, request.ParentId, request.CostCenterId, request.ArabicName);

        await repository.AddAsync(orgUnit, cancellationToken);

        // The first OrgUnitParentHistory row (P1 gap-analysis finding: org-structure effective dating) --
        // every subsequent move is recorded relative to this one, so a unit's parent as of any date from
        // its creation onward is always answerable.
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        await unitOfWork.Repository<OrgUnitParentHistory>().AddAsync(
            OrgUnitParentHistory.Create(orgUnit.Id, request.ParentId, today), cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(orgUnit.Id);
    }
}
