using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Commands.CreateJobDescription;

public sealed record CreateJobDescriptionCommand(
    Guid JobId,
    string Purpose,
    string? Duties,
    string? Responsibilities,
    string? Authorities,
    string? ReportingRelationships,
    string? RequiredEducation,
    string? RequiredExperience,
    string? RequiredSkills,
    string? RequiredCertifications,
    string? RequiredLicenses,
    string? RequiredCompetencies,
    string? Kpis,
    string? PhysicalRequirements,
    string? WorkingConditions,
    string? RiskExposure) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:job-descriptions:write";
}
