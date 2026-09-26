using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Training.Sessions.Queries.ListSessions;

public sealed class ListSessionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSessionsQuery, Result<PagedResult<TrainingSessionDto>>>
{
    public async Task<Result<PagedResult<TrainingSessionDto>>> Handle(ListSessionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.TrainingSessions.AsNoTracking();

        if (request.CourseId is not null)
            query = query.Where(s => s.CourseId == request.CourseId);

        if (request.Status is not null)
            query = query.Where(s => s.Status == request.Status);

        if (request.DeliveryMode is not null)
            query = query.Where(s => s.DeliveryMode == request.DeliveryMode);

        var joined =
            from s in query
            join c in dbContext.TrainingCourses.AsNoTracking() on s.CourseId equals c.Id
            orderby s.StartDate descending, s.Id
            select new { s, c };

        var totalCount = await joined.CountAsync(cancellationToken);

        // Materialize the page first, then backfill enrolled counts with a single grouped query --
        // avoids relying on EF Core's translation of a correlated-count inside the main projection.
        var page = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new
            {
                x.s.Id,
                x.s.CourseId,
                x.c.Code,
                x.c.Name,
                x.s.DeliveryMode,
                x.s.StartDate,
                x.s.EndDate,
                x.s.Location,
                x.s.InstructorName,
                x.s.Capacity,
                x.s.Cost,
                x.s.Status,
                x.s.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var sessionIds = page.Select(x => x.Id).ToList();

        var enrolledCounts = await dbContext.TrainingEnrollments.AsNoTracking()
            .Where(e => sessionIds.Contains(e.SessionId) && e.Status == TrainingEnrollmentStatus.Enrolled)
            .GroupBy(e => e.SessionId)
            .Select(g => new { SessionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.SessionId, g => g.Count, cancellationToken);

        var items = page
            .Select(x => new TrainingSessionDto(
                x.Id, x.CourseId, x.Code, x.Name, x.DeliveryMode.ToString(), x.StartDate, x.EndDate, x.Location,
                x.InstructorName, x.Capacity, x.Cost, x.Status.ToString(), enrolledCounts.GetValueOrDefault(x.Id), x.CreatedAt))
            .ToList();

        return Result.Success(new PagedResult<TrainingSessionDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
