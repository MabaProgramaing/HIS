using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Applications.Queries.GetApplicationComparison;

/// <summary>Structured comparison between candidates applying to the same requisition (spec §14).</summary>
public sealed record ApplicationComparisonRowDto(
    Guid ApplicationId,
    string ApplicationNumber,
    Guid CandidateId,
    string CandidateName,
    string Stage,
    int InterviewCount,
    int ScorecardCount,
    double? AverageTechnicalScore,
    double? AverageBehavioralScore,
    double? AverageClinicalScore,
    double? AverageOverallScore,
    int RecommendCount,
    int NotRecommendCount);

public sealed record GetApplicationComparisonQuery(Guid RequisitionId) : IQuery<Result<List<ApplicationComparisonRowDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:applications:read";
}
