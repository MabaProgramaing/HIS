using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Surveys.DTOs;
using GreenLand.Application.Features.Hr.Surveys.Queries.ListSurveys;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Surveys;

/// <summary>The surveys an employee can currently respond to -- always filtered to Active, gated by the
/// baseline hr:ess:access permission rather than the admin hr:surveys:read.</summary>
public sealed record EssListActiveSurveysQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<SurveyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListActiveSurveysQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<EssListActiveSurveysQuery, Result<PagedResult<SurveyDto>>>
{
    public async Task<Result<PagedResult<SurveyDto>>> Handle(EssListActiveSurveysQuery request, CancellationToken cancellationToken)
    {
        var query = new ListSurveysQuery(null, SurveyStatus.Active, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListSurveysQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
