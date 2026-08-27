using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Surveys.DTOs;
using GreenLand.Application.Features.Hr.Surveys.Queries.GetSurveyById;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Surveys;

/// <summary>Lets an employee fetch one survey's own questions to render a response form -- composed
/// (not re-dispatched) from <see cref="GetSurveyByIdQueryHandler"/> the same way <c>EssGetMyProfileQuery</c>
/// reuses <c>GetEmployeeByIdQueryHandler</c>, so the admin hr:surveys:read permission is never checked;
/// gated on the baseline hr:ess:access instead. Restricted to Active surveys, matching
/// <see cref="EssListActiveSurveysQuery"/>'s own restriction -- an employee has no reason to see a
/// Draft/Closed survey's structure through this self-service path.</summary>
public sealed record EssGetSurveyByIdQuery(Guid Id) : IQuery<Result<SurveyDetailDto>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssGetSurveyByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<EssGetSurveyByIdQuery, Result<SurveyDetailDto>>
{
    public async Task<Result<SurveyDetailDto>> Handle(EssGetSurveyByIdQuery request, CancellationToken cancellationToken)
    {
        var result = await new GetSurveyByIdQueryHandler(dbContext).Handle(new GetSurveyByIdQuery(request.Id), cancellationToken);

        if (result.IsFailure)
            return result;

        if (result.Value.Survey.Status != nameof(SurveyStatus.Active))
            return Result.Failure<SurveyDetailDto>(Error.NotFound("Survey.NotFound", $"Survey '{request.Id}' was not found."));

        return result;
    }
}
