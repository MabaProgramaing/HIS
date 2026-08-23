using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Jobs.Commands.CreateJob;

public sealed record CreateJobCommand(
    string Code,
    string Name,
    Guid JobFamilyId,
    Guid? JobGradeId,
    string? ArabicName,
    string? JobFunction,
    string? JobCategory,
    string? JobLevel,
    string? CareerLevel,
    string? Description,
    string? Responsibilities,
    string? RequiredQualifications,
    string? RequiredEducation,
    int? MinimumExperienceYears,
    string? RequiredSkills,
    string? WorkingConditions,
    string? PhysicalRequirements,
    RiskClassification RiskClassification) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:jobs:write";
}
