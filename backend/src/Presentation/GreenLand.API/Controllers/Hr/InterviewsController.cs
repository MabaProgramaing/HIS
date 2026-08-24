using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Interviews.Commands.CancelInterview;
using GreenLand.Application.Features.Hr.Interviews.Commands.CompleteInterview;
using GreenLand.Application.Features.Hr.Interviews.Commands.MarkInterviewNoShow;
using GreenLand.Application.Features.Hr.Interviews.Commands.RescheduleInterview;
using GreenLand.Application.Features.Hr.Interviews.Commands.ScheduleInterview;
using GreenLand.Application.Features.Hr.Interviews.Commands.SubmitScorecard;
using GreenLand.Application.Features.Hr.Interviews.Queries.GetInterviewById;
using GreenLand.Application.Features.Hr.Interviews.Queries.ListInterviewsByApplication;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/interviews")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class InterviewsController(ISender sender) : ControllerBase
{
    public sealed record RescheduleRequest(DateTimeOffset NewScheduledAt);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid applicationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListInterviewsByApplicationQuery(applicationId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetInterviewByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Schedule(ScheduleInterviewCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reschedule")]
    public async Task<IActionResult> Reschedule(Guid id, [FromBody] RescheduleRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RescheduleInterviewCommand(id, request.NewScheduledAt), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelInterviewCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteInterviewCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/no-show")]
    public async Task<IActionResult> NoShow(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkInterviewNoShowCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/scorecards")]
    [Idempotent]
    public async Task<IActionResult> SubmitScorecard(Guid id, [FromBody] SubmitScorecardCommand command, CancellationToken cancellationToken)
    {
        if (id != command.InterviewId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
