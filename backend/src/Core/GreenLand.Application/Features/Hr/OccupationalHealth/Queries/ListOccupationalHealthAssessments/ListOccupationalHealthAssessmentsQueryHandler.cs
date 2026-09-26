using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Queries.ListOccupationalHealthAssessments;

/// <summary>Masks Notes/RestrictionDetails/CancellationReason (spec §82) unless the caller holds
/// <c>hr:occupational-health:details:read</c>; see <see cref="GetOccupationalHealthAssessmentById.GetOccupationalHealthAssessmentByIdQueryHandler"/>
/// for the same treatment on a single assessment.</summary>
public sealed class ListOccupationalHealthAssessmentsQueryHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<ListOccupationalHealthAssessmentsQuery, Result<PagedResult<OccupationalHealthAssessmentDto>>>
{
    public async Task<Result<PagedResult<OccupationalHealthAssessmentDto>>> Handle(ListOccupationalHealthAssessmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OccupationalHealthAssessments.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(a => a.EmployeeId == request.EmployeeId);

        if (request.AssessmentType is not null)
            query = query.Where(a => a.AssessmentType == request.AssessmentType);

        if (request.Status is not null)
            query = query.Where(a => a.Status == request.Status);

        var joined =
            from a in query
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            orderby a.ScheduledDate descending, a.Id
            select new { a, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new OccupationalHealthAssessmentDto(
                x.a.Id, x.a.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber, x.a.AssessmentType.ToString(),
                x.a.ScheduledDate, x.a.Notes, x.a.Status.ToString(), x.a.ConductedBy, x.a.FitnessStatus == null ? null : x.a.FitnessStatus.ToString(),
                x.a.RestrictionDetails, x.a.RestrictionStartDate, x.a.RestrictionEndDate, x.a.NextAssessmentDueDate,
                x.a.CompletedAt, x.a.CancelledAt, x.a.CancellationReason, x.a.CreatedAt))
            .ToListAsync(cancellationToken);

        if (!currentUser.HasPermission(OccupationalHealthAssessmentDto.DetailsPermissionCode))
            items = items.Select(x => x.WithDetailsMasked()).ToList();
        else if (items.Count > 0)
        {
            await auditService.RecordAsync(
                AuditEventTypes.HrOccupationalHealthDetailsViewed, AuditResults.Success,
                actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
                metadata: $"{{\"assessmentIds\":[{string.Join(",", items.Select(x => $"\"{x.Id}\""))}]}}",
                cancellationToken: cancellationToken);
        }

        return Result.Success(new PagedResult<OccupationalHealthAssessmentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
