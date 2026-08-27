using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Application.Features.Hr.Training.Queries.GetExpiringMandatoryTrainings;
using GreenLand.Application.Features.Hr.Training.Queries.GetTrainingComplianceMatrix;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static GreenLand.Application.Features.Hr.Reports.ReportRowBuilder;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetTrainingReport;

/// <summary>
/// Training Reports (spec §115). MandatoryTrainingCompliance and MissingTraining both flatten
/// <c>GetTrainingComplianceMatrixQueryHandler</c>'s employee x course matrix (called directly, not via
/// MediatR -- see this query's own doc comment for why) into two different views of the same underlying
/// data: an aggregate compliance % per employee, and the raw list of Missing course assignments. Paginated
/// at the employee level via that matrix, so a Missing-training page may show fewer than PageSize rows when
/// some employees on that page have nothing missing. ExpiringTraining reuses
/// <c>GetExpiringMandatoryTrainingsQueryHandler</c> as-is, which does not support Org Unit/Facility scoping
/// -- that limitation is inherited here rather than re-derived. TrainingCost sums the real
/// <see cref="TrainingSession.Cost"/> field per session, matching <c>WorkforceCostingCalculator</c>'s own
/// definition of training cost.
/// </summary>
public sealed class GetTrainingReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetTrainingReportQuery, Result<ReportResultDto>>
{
    public async Task<Result<ReportResultDto>> Handle(GetTrainingReportQuery request, CancellationToken cancellationToken)
    {
        return request.ReportType switch
        {
            TrainingReportType.MandatoryTrainingCompliance => Result.Success(await BuildComplianceAsync(request, cancellationToken)),
            TrainingReportType.CourseCompletion => Result.Success(await BuildCourseCompletionAsync(request, cancellationToken)),
            TrainingReportType.ExpiringTraining => Result.Success(await BuildExpiringTrainingAsync(request, cancellationToken)),
            TrainingReportType.MissingTraining => Result.Success(await BuildMissingTrainingAsync(request, cancellationToken)),
            TrainingReportType.TrainingCost => Result.Success(await BuildTrainingCostAsync(request, cancellationToken)),
            TrainingReportType.EmployeeTrainingHistory => Result.Success(await BuildEmployeeTrainingHistoryAsync(request, cancellationToken)),
            _ => Result.Failure<ReportResultDto>(Error.Validation("Report.InvalidType", "Unsupported training report type."))
        };
    }

    private async Task<ReportResultDto> BuildComplianceAsync(GetTrainingReportQuery request, CancellationToken cancellationToken)
    {
        var matrixHandler = new GetTrainingComplianceMatrixQueryHandler(dbContext, dateTimeProvider);
        var matrixQuery = new GetTrainingComplianceMatrixQuery(request.OrgUnitId, request.FacilityId, request.PageNumber, request.PageSize);
        var matrixResult = await matrixHandler.Handle(matrixQuery, cancellationToken);

        if (matrixResult.IsFailure)
            return new ReportResultDto([], [], 0, request.PageNumber, request.PageSize);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("applicableCourses", "Applicable Courses"), new("completed", "Completed"),
            new("expiring", "Expiring"), new("expired", "Expired"), new("missing", "Missing"), new("scheduled", "Scheduled"),
            new("compliancePercent", "Compliance %")
        };

        var rows = matrixResult.Value.Items.Select(employee =>
        {
            var total = employee.Courses.Count;
            var completed = employee.Courses.Count(c => c.Status == "Completed");

            return (IReadOnlyDictionary<string, object?>)Row(columns, employee.EmployeeName, total, completed,
                employee.Courses.Count(c => c.Status == "Expiring"), employee.Courses.Count(c => c.Status == "Expired"),
                employee.Courses.Count(c => c.Status == "Missing"), employee.Courses.Count(c => c.Status == "Scheduled"),
                total == 0 ? (decimal?)null : Math.Round(completed * 100m / total, 1));
        }).ToList();

        return new ReportResultDto(columns, rows, matrixResult.Value.TotalCount, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildMissingTrainingAsync(GetTrainingReportQuery request, CancellationToken cancellationToken)
    {
        var matrixHandler = new GetTrainingComplianceMatrixQueryHandler(dbContext, dateTimeProvider);
        var matrixQuery = new GetTrainingComplianceMatrixQuery(request.OrgUnitId, request.FacilityId, request.PageNumber, request.PageSize);
        var matrixResult = await matrixHandler.Handle(matrixQuery, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("employeeNumber", "Employee Number"), new("courseCode", "Course Code"), new("courseName", "Course Name")
        };

        if (matrixResult.IsFailure)
            return new ReportResultDto(columns, [], 0, request.PageNumber, request.PageSize);

        var rows = matrixResult.Value.Items
            .SelectMany(employee => employee.Courses
                .Where(c => c.Status == "Missing")
                .Select(c => (IReadOnlyDictionary<string, object?>)Row(columns, employee.EmployeeName, employee.EmployeeNumber, c.CourseCode, c.CourseName)))
            .ToList();

        return new ReportResultDto(columns, rows, matrixResult.Value.TotalCount, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildExpiringTrainingAsync(GetTrainingReportQuery request, CancellationToken cancellationToken)
    {
        var handler = new GetExpiringMandatoryTrainingsQueryHandler(dbContext, dateTimeProvider);
        var result = await handler.Handle(
            new GetExpiringMandatoryTrainingsQuery(request.DaysAhead, request.PageNumber, request.PageSize), cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("employeeNumber", "Employee Number"), new("courseCode", "Course Code"),
            new("courseName", "Course Name"), new("lastCompletedDate", "Last Completed"), new("expiryDate", "Expiry Date")
        };

        if (result.IsFailure)
            return new ReportResultDto(columns, [], 0, request.PageNumber, request.PageSize);

        var rows = result.Value.Items.Select(t => (IReadOnlyDictionary<string, object?>)Row(columns,
            t.EmployeeName, t.EmployeeNumber, t.CourseCode, t.CourseName, t.LastCompletedDate, t.ExpiryDate)).ToList();

        return new ReportResultDto(columns, rows, result.Value.TotalCount, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildCourseCompletionAsync(GetTrainingReportQuery request, CancellationToken cancellationToken)
    {
        var sessionsQuery = dbContext.TrainingSessions.AsNoTracking().AsQueryable();

        if (request.CourseId is not null)
            sessionsQuery = sessionsQuery.Where(s => s.CourseId == request.CourseId);

        var sessions = await (
            from s in sessionsQuery
            join c in dbContext.TrainingCourses.AsNoTracking() on s.CourseId equals c.Id
            select new { s.Id, s.StartDate, s.EndDate, s.DeliveryMode, s.Status, CourseCode = c.Code, CourseName = c.Name })
            .ToListAsync(cancellationToken);

        var sessionIds = sessions.Select(s => s.Id).ToList();

        var enrollments = await dbContext.TrainingEnrollments.AsNoTracking()
            .Where(e => sessionIds.Contains(e.SessionId))
            .ToListAsync(cancellationToken);

        var enrollmentsBySession = enrollments.GroupBy(e => e.SessionId).ToDictionary(g => g.Key, g => g.ToList());

        var columns = new List<ReportColumn>
        {
            new("courseCode", "Course Code"), new("courseName", "Course Name"), new("startDate", "Start Date"),
            new("endDate", "End Date"), new("deliveryMode", "Delivery Mode"), new("enrolledCount", "Enrolled"),
            new("completedCount", "Completed"), new("failedCount", "Failed"), new("noShowCount", "No-Show"),
            new("completionRatePercent", "Completion Rate %")
        };

        var data = sessions.OrderByDescending(s => s.StartDate).Select(s =>
        {
            var sessionEnrollments = enrollmentsBySession.GetValueOrDefault(s.Id, []);
            var relevant = sessionEnrollments.Where(e => e.Status != TrainingEnrollmentStatus.Cancelled).ToList();
            var completed = relevant.Count(e => e.Status == TrainingEnrollmentStatus.Completed);

            return Row(columns, s.CourseCode, s.CourseName, s.StartDate, s.EndDate, s.DeliveryMode.ToString(),
                sessionEnrollments.Count, completed, relevant.Count(e => e.Status == TrainingEnrollmentStatus.Failed),
                relevant.Count(e => e.Status == TrainingEnrollmentStatus.NoShow),
                relevant.Count == 0 ? (decimal?)null : Math.Round(completed * 100m / relevant.Count, 1));
        });

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildTrainingCostAsync(GetTrainingReportQuery request, CancellationToken cancellationToken)
    {
        var sessionsQuery = dbContext.TrainingSessions.AsNoTracking().Where(s => s.Cost != null);

        if (request.CourseId is not null)
            sessionsQuery = sessionsQuery.Where(s => s.CourseId == request.CourseId);

        if (request.PeriodStart is not null)
            sessionsQuery = sessionsQuery.Where(s => s.EndDate >= request.PeriodStart);

        if (request.PeriodEnd is not null)
            sessionsQuery = sessionsQuery.Where(s => s.StartDate <= request.PeriodEnd);

        var sessions = await (
            from s in sessionsQuery
            join c in dbContext.TrainingCourses.AsNoTracking() on s.CourseId equals c.Id
            select new { s.Id, s.StartDate, s.EndDate, Cost = s.Cost!.Value, CourseCode = c.Code, CourseName = c.Name })
            .ToListAsync(cancellationToken);

        var sessionIds = sessions.Select(s => s.Id).ToList();

        var enrollmentCounts = await dbContext.TrainingEnrollments.AsNoTracking()
            .Where(e => sessionIds.Contains(e.SessionId) && e.Status != TrainingEnrollmentStatus.Cancelled)
            .GroupBy(e => e.SessionId)
            .Select(g => new { SessionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SessionId, x => x.Count, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("courseCode", "Course Code"), new("courseName", "Course Name"), new("startDate", "Start Date"),
            new("endDate", "End Date"), new("enrollmentCount", "Enrollments"), new("cost", "Cost"), new("costPerEnrollment", "Cost per Enrollment")
        };

        var data = sessions.OrderByDescending(s => s.Cost).Select(s =>
        {
            var enrollmentCount = enrollmentCounts.GetValueOrDefault(s.Id, 0);

            return Row(columns, s.CourseCode, s.CourseName, s.StartDate, s.EndDate, enrollmentCount, s.Cost,
                enrollmentCount == 0 ? (decimal?)null : Math.Round(s.Cost / enrollmentCount, 2));
        });

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildEmployeeTrainingHistoryAsync(GetTrainingReportQuery request, CancellationToken cancellationToken)
    {
        var enrollments = await (
            from e in dbContext.TrainingEnrollments.AsNoTracking()
            where e.EmployeeId == request.EmployeeId
            join s in dbContext.TrainingSessions.AsNoTracking() on e.SessionId equals s.Id
            join c in dbContext.TrainingCourses.AsNoTracking() on s.CourseId equals c.Id
            orderby e.EnrolledAt descending
            select new
            {
                CourseCode = c.Code, CourseName = c.Name, s.StartDate, s.EndDate, e.Status,
                e.CompletionDate, e.Score, e.CertificateReference
            })
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("courseCode", "Course Code"), new("courseName", "Course Name"), new("sessionStart", "Session Start"),
            new("sessionEnd", "Session End"), new("status", "Status"), new("completionDate", "Completion Date"),
            new("score", "Score"), new("certificateReference", "Certificate Reference")
        };

        var data = enrollments.Select(e => Row(columns, e.CourseCode, e.CourseName, e.StartDate, e.EndDate,
            e.Status.ToString(), e.CompletionDate, e.Score, e.CertificateReference));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }
}
