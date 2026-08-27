using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Surveys.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Surveys.Queries.ListSurveys;

public sealed record ListSurveysQuery(SurveyType? SurveyType = null, SurveyStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<SurveyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:surveys:read";
}
