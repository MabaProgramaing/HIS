using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Training.Queries.GetTrainingComplianceMatrix;

public sealed class GetTrainingComplianceMatrixQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetTrainingComplianceMatrixQuery, Result<PagedResult<TrainingComplianceRowDto>>>
{
    private const int ExpiringWithinDays = 60;

    public async Task<Result<PagedResult<TrainingComplianceRowDto>>> Handle(
        GetTrainingComplianceMatrixQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

        var courses = await dbContext.TrainingCourses.AsNoTracking()
            .Where(c => c.IsActive && c.IsMandatory)
            .Select(c => new { c.Id, c.Code, c.Name, c.ValidityMonths, c.PositionId, c.JobId, c.OrgUnitId, c.FacilityId })
            .ToListAsync(cancellationToken);

        var employeeQuery =
            from e in dbContext.Employees.AsNoTracking()
            where e.IsActive
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            select new { e.Id, e.EmployeeNumber, e.Name, PositionId = p.Id, p.JobId, p.OrgUnitId, p.FacilityId };

        if (request.OrgUnitId is not null)
            employeeQuery = employeeQuery.Where(x => x.OrgUnitId == request.OrgUnitId);

        if (request.FacilityId is not null)
            employeeQuery = employeeQuery.Where(x => x.FacilityId == request.FacilityId);

        var totalCount = await employeeQuery.CountAsync(cancellationToken);

        var employees = await employeeQuery
            .OrderBy(x => x.Name.FirstName).ThenBy(x => x.Name.LastName).ThenBy(x => x.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new
            {
                x.Id,
                x.EmployeeNumber,
                EmployeeName = x.Name.FirstName + " " + x.Name.LastName,
                x.PositionId,
                x.JobId,
                x.OrgUnitId,
                x.FacilityId
            })
            .ToListAsync(cancellationToken);

        if (employees.Count == 0 || courses.Count == 0)
        {
            var emptyRows = employees
                .Select(e => new TrainingComplianceRowDto(e.Id, e.EmployeeName, e.EmployeeNumber, []))
                .ToList();

            return Result.Success(new PagedResult<TrainingComplianceRowDto>(emptyRows, totalCount, request.PageNumber, request.PageSize));
        }

        var employeeIds = employees.Select(e => e.Id).ToList();
        var courseIds = courses.Select(c => c.Id).ToList();

        var completions = await (
            from en in dbContext.TrainingEnrollments.AsNoTracking()
            where en.Status == TrainingEnrollmentStatus.Completed && en.CompletionDate != null && employeeIds.Contains(en.EmployeeId)
            join s in dbContext.TrainingSessions.AsNoTracking() on en.SessionId equals s.Id
            where courseIds.Contains(s.CourseId)
            select new { en.EmployeeId, s.CourseId, en.CompletionDate })
            .ToListAsync(cancellationToken);

        var latestCompletion = completions
            .GroupBy(x => (x.EmployeeId, x.CourseId))
            .ToDictionary(g => g.Key, g => g.Max(x => x.CompletionDate!.Value));

        var futureEnrollments = await (
            from en in dbContext.TrainingEnrollments.AsNoTracking()
            where en.Status == TrainingEnrollmentStatus.Enrolled && employeeIds.Contains(en.EmployeeId)
            join s in dbContext.TrainingSessions.AsNoTracking() on en.SessionId equals s.Id
            where courseIds.Contains(s.CourseId) && s.StartDate >= today
            select new { en.EmployeeId, s.CourseId })
            .ToListAsync(cancellationToken);

        var scheduledSet = futureEnrollments.Select(x => (x.EmployeeId, x.CourseId)).ToHashSet();

        var rows = employees.Select(employee =>
        {
            // Same "all null = applies to everyone" scoping match as the expiring-mandatory-trainings query.
            var applicableCourses = courses.Where(course =>
                (course.PositionId is null || course.PositionId == employee.PositionId) &&
                (course.JobId is null || course.JobId == employee.JobId) &&
                (course.OrgUnitId is null || course.OrgUnitId == employee.OrgUnitId) &&
                (course.FacilityId is null || course.FacilityId == employee.FacilityId));

            var courseStatuses = applicableCourses.Select(course =>
            {
                string status;

                if (latestCompletion.TryGetValue((employee.Id, course.Id), out var completedOn))
                {
                    if (course.ValidityMonths is null)
                    {
                        status = "Completed";
                    }
                    else
                    {
                        var expiryDate = completedOn.AddMonths(course.ValidityMonths.Value);
                        status = expiryDate < today ? "Expired"
                            : expiryDate <= today.AddDays(ExpiringWithinDays) ? "Expiring"
                            : "Completed";
                    }
                }
                else
                {
                    status = "Missing";
                }

                // A currently-valid or near-term-expiring completion always wins. Only "Missing" or an
                // already-expired completion gets promoted to "Scheduled" when a future enrolled session
                // exists for the same course -- the employee is already signed up for the renewal.
                if (status is "Missing" or "Expired" && scheduledSet.Contains((employee.Id, course.Id)))
                    status = "Scheduled";

                return new TrainingComplianceCourseStatusDto(course.Id, course.Code, course.Name, status);
            }).ToList();

            return new TrainingComplianceRowDto(employee.Id, employee.EmployeeName, employee.EmployeeNumber, courseStatuses);
        }).ToList();

        return Result.Success(new PagedResult<TrainingComplianceRowDto>(rows, totalCount, request.PageNumber, request.PageSize));
    }
}
