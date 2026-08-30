using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Positions.Commands.UpdatePosition;

public sealed class UpdatePositionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdatePositionCommand, Result>
{
    public async Task<Result> Handle(UpdatePositionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Position>();

        var position = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (position is null)
            return Result.Failure(Error.NotFound("Position.NotFound", $"Position '{request.Id}' was not found."));

        var jobExists = await dbContext.Jobs.AsNoTracking().AnyAsync(j => j.Id == request.JobId, cancellationToken);

        if (!jobExists)
            return Result.Failure(Error.Validation("Position.InvalidJob", "The specified job does not exist."));

        var orgUnitInFacility = await dbContext.OrgUnits.AsNoTracking()
            .AnyAsync(u => u.Id == request.OrgUnitId && u.FacilityId == position.FacilityId, cancellationToken);

        if (!orgUnitInFacility)
            return Result.Failure(Error.Validation("Position.InvalidOrgUnit", "The specified org unit does not exist in this position's facility."));

        if (request.CostCenterId is not null)
        {
            var costCenterInFacility = await dbContext.CostCenters.AsNoTracking()
                .AnyAsync(c => c.Id == request.CostCenterId && c.FacilityId == position.FacilityId, cancellationToken);

            if (!costCenterInFacility)
                return Result.Failure(Error.Validation("Position.InvalidCostCenter", "The specified cost center does not exist in this position's facility."));
        }

        if (request.JobGradeId is not null)
        {
            var jobGradeExists = await dbContext.JobGrades.AsNoTracking().AnyAsync(g => g.Id == request.JobGradeId, cancellationToken);

            if (!jobGradeExists)
                return Result.Failure(Error.Validation("Position.InvalidJobGrade", "The specified job grade does not exist."));
        }

        if (request.ReportingPositionId is not null)
        {
            var reportingPositionExists = await dbContext.Positions.AsNoTracking()
                .AnyAsync(p => p.Id == request.ReportingPositionId, cancellationToken);

            if (!reportingPositionExists)
                return Result.Failure(Error.Validation("Position.InvalidReportingPosition", "The specified reporting position does not exist."));

            if (await PositionHierarchyGuard.WouldCreateCycleAsync(dbContext, position.Id, request.ReportingPositionId.Value, p => p.ReportingPositionId, cancellationToken))
                return Result.Failure(Error.Validation("Position.CyclicReportingChain", "This change would make the position report to itself, directly or indirectly."));
        }

        if (request.FunctionalManagerPositionId is not null)
        {
            var functionalManagerExists = await dbContext.Positions.AsNoTracking()
                .AnyAsync(p => p.Id == request.FunctionalManagerPositionId, cancellationToken);

            if (!functionalManagerExists)
                return Result.Failure(Error.Validation("Position.InvalidFunctionalManagerPosition", "The specified functional manager position does not exist."));

            if (await PositionHierarchyGuard.WouldCreateCycleAsync(dbContext, position.Id, request.FunctionalManagerPositionId.Value, p => p.FunctionalManagerPositionId, cancellationToken))
                return Result.Failure(Error.Validation("Position.CyclicFunctionalManagerChain", "This change would make the position functionally report to itself, directly or indirectly."));
        }

        position.Update(
            request.JobId,
            request.OrgUnitId,
            request.EmploymentType,
            request.CostCenterId,
            request.JobGradeId,
            request.Fte,
            request.BudgetedSalary,
            request.ReportingPositionId,
            request.FunctionalManagerPositionId,
            request.IsTemporary,
            request.IsActingRole,
            request.IsBudgeted);

        repository.Update(position);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
