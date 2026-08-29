using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OnCall.DTOs;
using GreenLand.Application.Features.Hr.WorkforceOperations.DTOs;
using GreenLand.Application.Features.Hr.WorkloadAssessments;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkforceOperations.Queries.GetWorkforceOperationsDashboard;

public sealed class GetWorkforceOperationsDashboardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetWorkforceOperationsDashboardQuery, Result<WorkforceOperationsDashboardDto>>
{
    public async Task<Result<WorkforceOperationsDashboardDto>> Handle(
        GetWorkforceOperationsDashboardQuery request, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;
        var today = DateOnly.FromDateTime(now.Date);

        var coverage = await StaffingCoverageCalculator.ComputeAsync(dbContext, request.FacilityId, request.OrgUnitId, cancellationToken);

        var onCallQuery = dbContext.OnCallAssignments.AsNoTracking().AsQueryable();

        if (request.OrgUnitId is not null)
            onCallQuery = onCallQuery.Where(a => a.OrgUnitId == request.OrgUnitId);

        if (request.FacilityId is not null)
        {
            var orgUnitIdsInFacility = dbContext.OrgUnits.AsNoTracking().Where(u => u.FacilityId == request.FacilityId).Select(u => u.Id);
            onCallQuery = onCallQuery.Where(a => orgUnitIdsInFacility.Contains(a.OrgUnitId));
        }

        // The "currently active" time-window check runs client-side -- same reason as
        // WorkforcePlanningCalculator's terminations filter: SQLite (this codebase's in-memory test fixture)
        // cannot translate a DateTimeOffset </> comparison server-side.
        var onCallInScope = await (
            from a in onCallQuery
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            join o in dbContext.OrgUnits.AsNoTracking() on a.OrgUnitId equals o.Id
            join b in dbContext.Employees.AsNoTracking() on a.BackupEmployeeId equals b.Id into backupJoin
            from backup in backupJoin.DefaultIfEmpty()
            select new
            {
                Dto = new OnCallAssignmentDto(
                    a.Id, a.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, a.OrgUnitId, o.Name,
                    a.Type.ToString(), a.Priority, a.BackupEmployeeId,
                    backup == null ? null : backup.Name.FirstName + " " + backup.Name.LastName,
                    a.ScheduledStart, a.ScheduledEnd),
                a.ScheduledStart,
                a.ScheduledEnd,
                a.Priority
            })
            .ToListAsync(cancellationToken);

        var activeOnCall = onCallInScope
            .Where(x => x.ScheduledStart <= now && x.ScheduledEnd > now)
            .OrderBy(x => x.Priority)
            .Select(x => x.Dto)
            .ToList();

        var exceptionsQuery =
            from r in dbContext.AttendanceRecords.AsNoTracking()
            where r.AttendanceDate == today && (r.HasMissingPunch || r.IsAbsent) && !r.IsOnApprovedLeave
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            select new { r, e, u, p.FacilityId };

        if (request.FacilityId is not null)
            exceptionsQuery = exceptionsQuery.Where(x => x.FacilityId == request.FacilityId);

        if (request.OrgUnitId is not null)
            exceptionsQuery = exceptionsQuery.Where(x => x.u.Id == request.OrgUnitId);

        var unresolvedPunches = await exceptionsQuery
            .OrderBy(x => x.u.Name).ThenBy(x => x.e.Name.FirstName)
            .Select(x => new WorkforceOperationsUnresolvedPunchDto(
                x.e.Id, x.e.Name.FirstName + " " + x.e.Name.LastName, x.u.Id, x.u.Name, x.r.HasMissingPunch, x.r.IsAbsent))
            .ToListAsync(cancellationToken);

        return Result.Success(new WorkforceOperationsDashboardDto(today, coverage, activeOnCall, unresolvedPunches));
    }
}
