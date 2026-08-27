using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Surveys.DTOs;

namespace GreenLand.Application.Features.Hr.Surveys.Queries.GetSurveyById;

public sealed record GetSurveyByIdQuery(Guid Id) : IQuery<Result<SurveyDetailDto>>, IRequirePermission
{
    public string PermissionCode => "hr:surveys:read";
}
