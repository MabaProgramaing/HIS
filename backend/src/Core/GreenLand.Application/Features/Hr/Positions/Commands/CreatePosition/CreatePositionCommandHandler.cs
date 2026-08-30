using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Positions.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Positions.Commands.CreatePosition;

/// <summary>A future <see cref="CreatePositionCommand.EffectiveDate"/> lands the new position on
/// <see cref="PositionStatus.Future"/> (P1 gap-analysis finding) instead of the ordinary
/// <see cref="PositionStatus.Vacant"/> default -- see <see cref="Position.ScheduleForFuture"/>. Omitting
/// it (the default) keeps the original behavior exactly.</summary>
public sealed class CreatePositionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreatePositionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePositionCommand request, CancellationToken cancellationToken)
    {
        var jobExists = await dbContext.Jobs.AsNoTracking().AnyAsync(j => j.Id == request.JobId, cancellationToken);

        if (!jobExists)
            return Result.Failure<Guid>(Error.Validation("Position.InvalidJob", "The specified job does not exist."));

        var facilityExists = await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

        if (!facilityExists)
            return Result.Failure<Guid>(Error.Validation("Position.InvalidFacility", "The specified facility does not exist."));

        var orgUnitInFacility = await dbContext.OrgUnits.AsNoTracking()
            .AnyAsync(u => u.Id == request.OrgUnitId && u.FacilityId == request.FacilityId, cancellationToken);

        if (!orgUnitInFacility)
            return Result.Failure<Guid>(Error.Validation("Position.InvalidOrgUnit", "The specified org unit does not exist in this facility."));

        if (request.CostCenterId is not null)
        {
            var costCenterInFacility = await dbContext.CostCenters.AsNoTracking()
                .AnyAsync(c => c.Id == request.CostCenterId && c.FacilityId == request.FacilityId, cancellationToken);

            if (!costCenterInFacility)
                return Result.Failure<Guid>(Error.Validation("Position.InvalidCostCenter", "The specified cost center does not exist in this facility."));
        }

        if (request.JobGradeId is not null)
        {
            var jobGradeExists = await dbContext.JobGrades.AsNoTracking().AnyAsync(g => g.Id == request.JobGradeId, cancellationToken);

            if (!jobGradeExists)
                return Result.Failure<Guid>(Error.Validation("Position.InvalidJobGrade", "The specified job grade does not exist."));
        }

        if (request.ReportingPositionId is not null)
        {
            var reportingPositionExists = await dbContext.Positions.AsNoTracking()
                .AnyAsync(p => p.Id == request.ReportingPositionId, cancellationToken);

            if (!reportingPositionExists)
                return Result.Failure<Guid>(Error.Validation("Position.InvalidReportingPosition", "The specified reporting position does not exist."));
        }

        if (request.FunctionalManagerPositionId is not null)
        {
            var functionalManagerExists = await dbContext.Positions.AsNoTracking()
                .AnyAsync(p => p.Id == request.FunctionalManagerPositionId, cancellationToken);

            if (!functionalManagerExists)
                return Result.Failure<Guid>(Error.Validation("Position.InvalidFunctionalManagerPosition", "The specified functional manager position does not exist."));
        }

        var establishment = await dbContext.WorkforceEstablishments.AsNoTracking()
            .Where(w => w.IsActive && w.FacilityId == request.FacilityId && w.OrgUnitId == request.OrgUnitId && w.JobId == request.JobId)
            .OrderByDescending(w => w.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        if (establishment is not null)
        {
            var existingCount = await dbContext.Positions.AsNoTracking()
                .CountAsync(p =>
                    p.FacilityId == request.FacilityId && p.OrgUnitId == request.OrgUnitId && p.JobId == request.JobId
                    && p.Status != PositionStatus.Abolished,
                    cancellationToken);

            if (existingCount >= establishment.ApprovedHeadcount)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "Position.HeadcountExceeded",
                    $"The approved headcount ({establishment.ApprovedHeadcount}) for this job in this org unit has already been reached."));
            }
        }

        var repository = unitOfWork.Repository<Position>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new PositionByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Position.CodeTaken", $"Position code '{code}' is already in use."));

        var position = Position.Create(
            request.Code,
            request.JobId,
            request.FacilityId,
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

        if (request.EffectiveDate > DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date))
            position.ScheduleForFuture(request.EffectiveDate.Value);

        await repository.AddAsync(position, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(position.Id);
    }
}
