using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.AddPipObjective;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.ClosePlan;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.CompletePipObjective;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.CreatePlan;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.ExtendPlan;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.GetPlanById;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.ListPipObjectives;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.ListPlans;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/performance-improvement-plans")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PerformanceImprovementPlansController(ISender sender) : ControllerBase
{
    public sealed record ObjectiveRequest(string Description, DateOnly TargetDate);

    public sealed record ExtendRequest(DateOnly NewEndDate);

    public sealed record CloseRequest(bool Successful, string? ClosureNotes);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] PipOutcome? outcome,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListPlansQuery(employeeId, outcome, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPlanByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreatePlanCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/extend")]
    public async Task<IActionResult> Extend(Guid id, [FromBody] ExtendRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ExtendPlanCommand(id, request.NewEndDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, [FromBody] CloseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ClosePlanCommand(id, request.Successful, request.ClosureNotes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/objectives")]
    public async Task<IActionResult> ListObjectives(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPipObjectivesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/objectives")]
    public async Task<IActionResult> AddObjective(Guid id, [FromBody] ObjectiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AddPipObjectiveCommand(id, request.Description, request.TargetDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("objectives/{objectiveId:guid}/complete")]
    public async Task<IActionResult> CompleteObjective(Guid objectiveId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompletePipObjectiveCommand(objectiveId), cancellationToken);
        return result.ToActionResult(this);
    }
}
