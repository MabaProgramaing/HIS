using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Queries.GetEnrollmentById;

public sealed class GetEnrollmentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEnrollmentByIdQuery, Result<TrainingEnrollmentDto>>
{
    public async Task<Result<TrainingEnrollmentDto>> Handle(GetEnrollmentByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from en in dbContext.TrainingEnrollments.AsNoTracking()
            where en.Id == request.Id
            join emp in dbContext.Employees.AsNoTracking() on en.EmployeeId equals emp.Id
            join s in dbContext.TrainingSessions.AsNoTracking() on en.SessionId equals s.Id
            join c in dbContext.TrainingCourses.AsNoTracking() on s.CourseId equals c.Id
            select new TrainingEnrollmentDto(
                en.Id, en.SessionId, s.CourseId, c.Code, c.Name, en.EmployeeId,
                emp.Name.FirstName + " " + emp.Name.LastName, emp.EmployeeNumber, en.Status.ToString(),
                en.EnrolledAt, en.CompletionDate, en.Score, en.CertificateReference, en.Notes))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<TrainingEnrollmentDto>(Error.NotFound("TrainingEnrollment.NotFound", $"Training enrollment '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
