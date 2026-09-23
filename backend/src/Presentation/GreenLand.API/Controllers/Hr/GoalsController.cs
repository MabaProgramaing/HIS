using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Goals.Commands.ActivateGoal;
using GreenLand.Application.Features.Hr.Goals.Commands.CancelGoal;
using GreenLand.Application.Features.Hr.Goals.Commands.CompleteGoal;
using GreenLand.Application.Features.Hr.Goals.Commands.CreateGoal;
using GreenLand.Application.Features.Hr.Goals.Commands.RecordGoalProgress;
using GreenLand.Application.Features.Hr.Goals.Commands.SetGoalEmployeeRating;
using GreenLand.Application.Features.Hr.Goals.Commands.SetGoalManagerRating;
using GreenLand.Application.Features.Hr.Goals.Queries.GetGoalById;
using GreenLand.Application.Features.Hr.Goals.Queries.ListGoalProgressUpdates;
using GreenLand.Application.Features.Hr.Goals.Queries.ListGoals;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/goals")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class GoalsController(ISender sender) : ControllerBase
{
    public sealed record ProgressRequest(decimal ProgressPercent, string? Evidence, Guid UpdatedById);

    public sealed record RatingRequest(decimal Rating);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] Guid? cycleId, [FromQuery] GoalLevel? level, [FromQuery] PerformanceGoalStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListGoalsQuery(employeeId, cycleId, level, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetGoalByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateGoalCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ActivateGoalCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/progress")]
    public async Task<IActionResult> ListProgress(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListGoalProgressUpdatesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/progress")]
    public async Task<IActionResult> RecordProgress(Guid id, [FromBody] ProgressRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordGoalProgressCommand(id, request.ProgressPercent, request.Evidence, request.UpdatedById), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteGoalCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelGoalCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/manager-rating")]
    public async Task<IActionResult> SetManagerRating(Guid id, [FromBody] RatingRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetGoalManagerRatingCommand(id, request.Rating), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/employee-rating")]
    public async Task<IActionResult> SetEmployeeRating(Guid id, [FromBody] RatingRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetGoalEmployeeRatingCommand(id, request.Rating), cancellationToken);
        return result.ToActionResult(this);
    }
}
