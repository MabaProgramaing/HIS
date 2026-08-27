using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Surveys.Commands.CloseSurvey;
using GreenLand.Application.Features.Hr.Surveys.Commands.CreateSurvey;
using GreenLand.Application.Features.Hr.Surveys.Commands.PublishSurvey;
using GreenLand.Application.Features.Hr.Surveys.Commands.SubmitSurveyResponse;
using GreenLand.Application.Features.Hr.Surveys.Queries.GetSurveyById;
using GreenLand.Application.Features.Hr.Surveys.Queries.GetSurveyResults;
using GreenLand.Application.Features.Hr.Surveys.Queries.ListSurveys;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Employee Surveys (spec §199): Engagement/Pulse/Exit/TrainingFeedback/EmployeeExperience,
/// with real anonymity support. The self-service submission endpoint lives on EssController instead,
/// since it must resolve the caller's own identity server-side -- see EssSubmitSurveyResponseCommand.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/surveys")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class SurveysController(ISender sender) : ControllerBase
{
    public sealed record SubmitResponseRequest(Guid? RespondingEmployeeId, IReadOnlyList<SubmitSurveyAnswerInput> Answers);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] SurveyType? surveyType, [FromQuery] SurveyStatus? status,
        [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListSurveysQuery(surveyType, status, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSurveyByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/results")]
    public async Task<IActionResult> GetResults(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSurveyResultsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateSurveyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishSurveyCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseSurveyCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Direct (non-ESS) response submission, e.g. for a paper-based or bulk-loaded response
    /// where the recording admin -- not the respondent -- is the authenticated caller. Requires the
    /// separate hr:surveys:respond permission, never the admin hr:surveys:write.</summary>
    [HttpPost("{id:guid}/responses")]
    [Idempotent]
    public async Task<IActionResult> SubmitResponse(Guid id, [FromBody] SubmitResponseRequest request, CancellationToken cancellationToken)
    {
        var command = new SubmitSurveyResponseCommand(id, request.RespondingEmployeeId, request.Answers);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
