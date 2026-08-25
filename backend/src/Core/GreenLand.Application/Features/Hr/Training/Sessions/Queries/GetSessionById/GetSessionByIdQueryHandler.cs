using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Training.Sessions.Queries.GetSessionById;

public sealed class GetSessionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSessionByIdQuery, Result<TrainingSessionDto>>
{
    public async Task<Result<TrainingSessionDto>> Handle(GetSessionByIdQuery request, CancellationToken cancellationToken)
    {
        var session = await (
            from s in dbContext.TrainingSessions.AsNoTracking()
            where s.Id == request.Id
            join c in dbContext.TrainingCourses.AsNoTracking() on s.CourseId equals c.Id
            select new { s, c })
            .FirstOrDefaultAsync(cancellationToken);

        if (session is null)
            return Result.Failure<TrainingSessionDto>(Error.NotFound("TrainingSession.NotFound", $"Training session '{request.Id}' was not found."));

        // Computed at read time from the enrollment rows themselves -- never stored on TrainingSession.
        var enrolledCount = await dbContext.TrainingEnrollments.AsNoTracking()
            .CountAsync(e => e.SessionId == request.Id && e.Status == TrainingEnrollmentStatus.Enrolled, cancellationToken);

        var dto = new TrainingSessionDto(
            session.s.Id, session.s.CourseId, session.c.Code, session.c.Name, session.s.DeliveryMode.ToString(),
            session.s.StartDate, session.s.EndDate, session.s.Location, session.s.InstructorName, session.s.Capacity,
            session.s.Cost, session.s.Status.ToString(), enrolledCount, session.s.CreatedAt);

        return Result.Success(dto);
    }
}
