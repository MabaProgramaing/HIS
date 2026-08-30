using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Commands.CreateScenario;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Commands.SetScenarioActive;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Commands.UpdateScenario;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Queries.CompareScenarios;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Queries.ListScenarios;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/workforce-planning-scenarios")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkforcePlanningScenariosController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    public sealed record CompareRequest(IReadOnlyList<Guid> ScenarioIds);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWorkforcePlanningScenariosQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("compare")]
    public async Task<IActionResult> Compare([FromBody] CompareRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompareWorkforcePlanningScenariosQuery(request.ScenarioIds), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateWorkforcePlanningScenarioCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateWorkforcePlanningScenarioCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetWorkforcePlanningScenarioActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
