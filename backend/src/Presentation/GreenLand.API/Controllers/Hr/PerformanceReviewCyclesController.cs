using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.ActivateCycle;
using GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.CloseCycle;
using GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.CreateCycle;
using GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.UpdateCycleWeights;
using GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Queries.GetCycleById;
using GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Queries.ListCycles;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/performance-review-cycles")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PerformanceReviewCyclesController(ISender sender) : ControllerBase
{
    public sealed record WeightsRequest(decimal GoalsWeight, decimal CompetenciesWeight, decimal BehaviorWeight, decimal AttendanceWeight);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] PerformanceReviewCycleStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListCyclesQuery(status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCycleByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateCycleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/weights")]
    public async Task<IActionResult> UpdateWeights(Guid id, [FromBody] WeightsRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateCycleWeightsCommand(id, request.GoalsWeight, request.CompetenciesWeight, request.BehaviorWeight, request.AttendanceWeight),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ActivateCycleCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseCycleCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
