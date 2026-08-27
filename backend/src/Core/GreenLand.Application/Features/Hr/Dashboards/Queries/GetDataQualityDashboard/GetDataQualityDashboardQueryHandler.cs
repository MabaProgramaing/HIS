using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetDataQualityDashboard;

/// <summary>
/// Spec §233's Data Quality Dashboard -- six honest, already-computable checks against fields this codebase
/// already models as nullable/optional, or states it already allows to drift (never a new required-ness
/// rule invented for this pass): <see cref="Employee.NationalId"/>/<see cref="Employee.BankAccountNumber"/>/
/// <see cref="Employee.PersonalEmail"/> missing on an active employee; an active employee whose
/// <see cref="Employee.Nationality"/> differs from their facility's <see cref="Facility.Country"/> (a soft
/// signal, not a hard rule -- silently skipped when either is unset) with no current active
/// <see cref="WorkAuthorization"/>; a <see cref="Position"/> marked <see cref="PositionStatus.Filled"/> with
/// no matching active employee; and an <see cref="EmploymentContract"/> past its own
/// <see cref="EmploymentContract.EndDate"/> that is still <see cref="ContractStatus.Active"/> -- a real
/// data-integrity smell distinct from <c>ContractExpiryNotificationJob</c>, which only notifies ahead of the
/// date rather than flagging a contract that has already lapsed without anyone updating its status.
/// </summary>
public sealed class GetDataQualityDashboardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetDataQualityDashboardQuery, Result<DataQualityDashboardDto>>
{
    public async Task<Result<DataQualityDashboardDto>> Handle(GetDataQualityDashboardQuery request, CancellationToken cancellationToken)
    {
        var checks = new List<DataQualityCheckDto>
        {
            await ComputeMissingFieldCheckAsync(
                "MissingNationalId", "Active employees with no National ID on file.", request.FacilityId,
                e => e.NationalId == null, cancellationToken),

            await ComputeMissingFieldCheckAsync(
                "MissingBankAccountNumber", "Active employees with no bank account number on file.", request.FacilityId,
                e => e.BankAccountNumber == null, cancellationToken),

            await ComputeMissingFieldCheckAsync(
                "MissingPersonalEmail", "Active employees with no personal email on file.", request.FacilityId,
                e => e.PersonalEmail == null, cancellationToken),

            await ComputeForeignNationalityMissingWorkAuthorizationAsync(request.FacilityId, cancellationToken),
            await ComputePositionFilledWithNoActiveEmployeeAsync(request.FacilityId, cancellationToken),
            await ComputeContractPastEndDateStillActiveAsync(request.FacilityId, cancellationToken)
        };

        return Result.Success(new DataQualityDashboardDto(checks));
    }

    private async Task<DataQualityCheckDto> ComputeMissingFieldCheckAsync(
        string checkCode, string description, Guid? facilityId, System.Linq.Expressions.Expression<Func<Employee, bool>> missingFieldPredicate,
        CancellationToken cancellationToken)
    {
        var query =
            from e in dbContext.Employees.AsNoTracking()
            where e.IsActive
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            select new { Employee = e, p.FacilityId };

        if (facilityId is not null)
            query = query.Where(x => x.FacilityId == facilityId);

        var employeeIds = await query
            .Select(x => x.Employee)
            .Where(missingFieldPredicate)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        return new DataQualityCheckDto(checkCode, description, employeeIds.Count, employeeIds);
    }

    private async Task<DataQualityCheckDto> ComputeForeignNationalityMissingWorkAuthorizationAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var query =
            from e in dbContext.Employees.AsNoTracking()
            where e.IsActive && e.Nationality != null
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id
            where f.Country != null && e.Nationality != f.Country
            select new { e.Id, p.FacilityId };

        if (facilityId is not null)
            query = query.Where(x => x.FacilityId == facilityId);

        var candidates = await query.Select(x => x.Id).ToListAsync(cancellationToken);

        var withActiveWorkAuthorization = await dbContext.WorkAuthorizations.AsNoTracking()
            .Where(w => candidates.Contains(w.EmployeeId) && w.IsCurrentVersion && w.Status == WorkAuthorizationStatus.Active)
            .Select(w => w.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var employeeIds = candidates.Except(withActiveWorkAuthorization).ToList();

        return new DataQualityCheckDto(
            "ForeignNationalityMissingWorkAuthorization",
            "Active employees whose nationality differs from their facility's country with no current active work authorization on file.",
            employeeIds.Count, employeeIds);
    }

    private async Task<DataQualityCheckDto> ComputePositionFilledWithNoActiveEmployeeAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var activeEmployeePositionIds = await dbContext.Employees.AsNoTracking()
            .Where(e => e.IsActive && e.EmploymentStatus == EmploymentStatus.Active)
            .Select(e => e.CurrentPositionId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var query = dbContext.Positions.AsNoTracking()
            .Where(p => p.Status == PositionStatus.Filled && !activeEmployeePositionIds.Contains(p.Id));

        if (facilityId is not null)
            query = query.Where(p => p.FacilityId == facilityId);

        var positionIds = await query.Select(p => p.Id).ToListAsync(cancellationToken);

        return new DataQualityCheckDto(
            "PositionFilledWithNoActiveEmployee", "Positions marked Filled with no matching active employee.", positionIds.Count, positionIds);
    }

    private async Task<DataQualityCheckDto> ComputeContractPastEndDateStillActiveAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var query =
            from c in dbContext.EmploymentContracts.AsNoTracking()
            where c.Status == ContractStatus.Active && c.EndDate != null && c.EndDate < today
            select c;

        if (facilityId is not null)
        {
            query =
                from c in query
                join p in dbContext.Positions.AsNoTracking() on c.PositionId equals p.Id
                where p.FacilityId == facilityId
                select c;
        }

        var contractIds = await query.Select(c => c.Id).ToListAsync(cancellationToken);

        return new DataQualityCheckDto(
            "ContractPastEndDateStillActive", "Employment contracts past their end date that are still marked Active.", contractIds.Count, contractIds);
    }
}
