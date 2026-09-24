using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Queries.ListEnrollments;

public sealed class ListEnrollmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEnrollmentsQuery, Result<PagedResult<TrainingEnrollmentDto>>>
{
    public async Task<Result<PagedResult<TrainingEnrollmentDto>>> Handle(ListEnrollmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.TrainingEnrollments.AsNoTracking();

        if (request.SessionId is not null)
            query = query.Where(e => e.SessionId == request.SessionId);

        if (request.EmployeeId is not null)
            query = query.Where(e => e.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(e => e.Status == request.Status);

        var joined =
            from en in query
            join emp in dbContext.Employees.AsNoTracking() on en.EmployeeId equals emp.Id
            join s in dbContext.TrainingSessions.AsNoTracking() on en.SessionId equals s.Id
            join c in dbContext.TrainingCourses.AsNoTracking() on s.CourseId equals c.Id
            orderby en.EnrolledAt descending, en.Id
            select new { en, emp, s, c };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new TrainingEnrollmentDto(
                x.en.Id, x.en.SessionId, x.s.CourseId, x.c.Code, x.c.Name, x.en.EmployeeId,
                x.emp.Name.FirstName + " " + x.emp.Name.LastName, x.emp.EmployeeNumber, x.en.Status.ToString(),
                x.en.EnrolledAt, x.en.CompletionDate, x.en.Score, x.en.CertificateReference, x.en.Notes))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<TrainingEnrollmentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
