using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Assessments.Commands.UpdateAssessment;

public sealed record UpdateAssessmentCommand(Guid Id, decimal? Score, string? Interpretation, string Findings, string? Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:assessments:write";
}
