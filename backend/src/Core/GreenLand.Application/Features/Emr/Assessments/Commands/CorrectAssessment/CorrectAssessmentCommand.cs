using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Assessments.Commands.CorrectAssessment;

/// <summary>
/// Corrects a recorded assessment: the original is marked entered in error with a coded reason and a new
/// assessment (same instrument, visit and assessment time) replaces it. Replaces the old in-place update.
/// </summary>
public sealed record CorrectAssessmentCommand(Guid Id, Guid ReasonItemId, decimal? Score, string? Interpretation, string Findings, string? Notes)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:assessments:write";
}

/// <summary>Withdraws an assessment that should never have been recorded, without replacing it.</summary>
public sealed record MarkAssessmentEnteredInErrorCommand(Guid Id, Guid ReasonItemId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:assessments:write";
}
