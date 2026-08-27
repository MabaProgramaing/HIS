using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Commands.CreateWorkloadAssessment;

public sealed record CreateWorkloadAssessmentCommand(
    Guid OrgUnitId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal? PatientVolume,
    decimal? BedOccupancy,
    decimal? Admissions,
    decimal? ErVisits,
    decimal? Surgeries,
    decimal? Procedures,
    decimal? LabTests,
    decimal? ImagingStudies,
    decimal? NursingHours,
    decimal? PatientAcuityScore,
    decimal? ServiceDemandIndex,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing:write";
}
