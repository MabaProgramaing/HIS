using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetTrainingReport;

/// <summary>
/// Training Reports (spec §115). MandatoryTrainingCompliance/ExpiringTraining/MissingTraining reuse
/// <c>GetTrainingComplianceMatrixQueryHandler</c>/<c>GetExpiringMandatoryTrainingsQueryHandler</c> directly
/// (invoked as plain classes, not re-dispatched through MediatR, so this report's own <c>hr:reports:read</c>
/// permission check is the only one that runs) rather than re-deriving their scoping/expiry logic.
/// EmployeeId is required for EmployeeTrainingHistory; CourseId narrows CourseCompletion/TrainingCost.
/// </summary>
public sealed record GetTrainingReportQuery(
    TrainingReportType ReportType,
    Guid? OrgUnitId = null,
    Guid? FacilityId = null,
    Guid? EmployeeId = null,
    Guid? CourseId = null,
    DateOnly? PeriodStart = null,
    DateOnly? PeriodEnd = null,
    int DaysAhead = 90,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<Result<ReportResultDto>>, IRequirePermission, IFacilityScopedReportQuery
{
    public string PermissionCode => "hr:reports:read";

    public Guid? FacilityId { get; set; } = FacilityId;
}
