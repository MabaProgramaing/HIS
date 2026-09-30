using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Training.Queries.GetExpiringMandatoryTrainings;

public sealed class GetExpiringMandatoryTrainingsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetExpiringMandatoryTrainingsQuery, Result<PagedResult<ExpiringMandatoryTrainingDto>>>
{
    public async Task<Result<PagedResult<ExpiringMandatoryTrainingDto>>> Handle(
        GetExpiringMandatoryTrainingsQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(request.DaysAhead);

        // A course with no ValidityMonths never expires, so it can never appear in this list.
        var courses = await dbContext.TrainingCourses.AsNoTracking()
            .Where(c => c.IsActive && c.IsMandatory && c.ValidityMonths != null)
            .Select(c => new { c.Id, c.Code, c.Name, c.ValidityMonths, c.PositionId, c.JobId, c.OrgUnitId, c.FacilityId })
            .ToListAsync(cancellationToken);

        if (courses.Count == 0)
            return Result.Success(new PagedResult<ExpiringMandatoryTrainingDto>([], 0, request.PageNumber, request.PageSize));

        var employees = await (
            from e in dbContext.Employees.AsNoTracking()
            where e.IsActive
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            select new
            {
                e.Id,
                e.EmployeeNumber,
                EmployeeName = e.Name.FirstName + " " + e.Name.LastName,
                PositionId = p.Id,
                p.JobId,
                p.OrgUnitId,
                p.FacilityId
            })
            .ToListAsync(cancellationToken);

        var employeeIds = employees.Select(e => e.Id).ToList();
        var courseIds = courses.Select(c => c.Id).ToList();

        // Bulk-fetch every completed enrollment for these employees/courses in one round trip, then
        // reduce to "latest completion per employee+course" in memory -- avoids one DB query per pair.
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

        var results = new List<ExpiringMandatoryTrainingDto>();

        foreach (var employee in employees)
        {
            foreach (var course in courses)
            {
                // "All null = applies to everyone" scoping convention (LeavePolicy/PayrollComponent):
                // every non-null scope field on the course must match the employee's current position.
                var applies = (course.PositionId is null || course.PositionId == employee.PositionId)
                    && (course.JobId is null || course.JobId == employee.JobId)
                    && (course.OrgUnitId is null || course.OrgUnitId == employee.OrgUnitId)
                    && (course.FacilityId is null || course.FacilityId == employee.FacilityId);

                if (!applies)
                    continue;

                // No completion at all is "Missing", not "Expiring" -- that's the compliance matrix's concern.
                if (!latestCompletion.TryGetValue((employee.Id, course.Id), out var lastCompleted))
                    continue;

                var expiryDate = lastCompleted.AddMonths(course.ValidityMonths!.Value);

                if (expiryDate >= today && expiryDate <= horizon)
                {
                    results.Add(new ExpiringMandatoryTrainingDto(
                        employee.Id, employee.EmployeeName, employee.EmployeeNumber,
                        course.Id, course.Code, course.Name, lastCompleted, expiryDate));
                }
            }
        }

        var ordered = results.OrderBy(r => r.ExpiryDate).ThenBy(r => r.EmployeeId).ThenBy(r => r.CourseId).ToList();
        var totalCount = ordered.Count;

        var page = ordered
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        return Result.Success(new PagedResult<ExpiringMandatoryTrainingDto>(page, totalCount, request.PageNumber, request.PageSize));
    }
}
