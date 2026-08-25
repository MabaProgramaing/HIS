using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Queries.GetDueOccupationalHealthAssessments;

public sealed class GetDueOccupationalHealthAssessmentsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetDueOccupationalHealthAssessmentsQuery, Result<PagedResult<OccupationalHealthAssessmentDto>>>
{
    public async Task<Result<PagedResult<OccupationalHealthAssessmentDto>>> Handle(GetDueOccupationalHealthAssessmentsQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(request.DaysAhead);

        var query = dbContext.OccupationalHealthAssessments.AsNoTracking()
            .Where(a => a.Status == OccupationalHealthAssessmentStatus.Completed
                && a.NextAssessmentDueDate != null && a.NextAssessmentDueDate >= today && a.NextAssessmentDueDate <= horizon);

        var joined =
            from a in query
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            orderby a.NextAssessmentDueDate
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

        return Result.Success(new PagedResult<OccupationalHealthAssessmentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
