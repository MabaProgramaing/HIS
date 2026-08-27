using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Surveys.DTOs;

namespace GreenLand.Application.Features.Hr.Surveys.Queries.GetSurveyResults;

public sealed record GetSurveyResultsQuery(Guid SurveyId) : IQuery<Result<SurveyResultsDto>>, IRequirePermission
{
    public string PermissionCode => "hr:surveys:read";
}
