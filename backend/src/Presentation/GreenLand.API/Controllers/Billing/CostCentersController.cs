using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.CostCenters.Commands.CreateCostCenter;
using GreenLand.Application.Features.Billing.CostCenters.Commands.SetCostCenterActive;
using GreenLand.Application.Features.Billing.CostCenters.Queries.ListCostCenters;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages cost centers -- a GL accounting dimension for cost allocation/analysis (spec §7-8),
/// hierarchical, and deliberately separate from HR's own facility-scoped cost centers. A Journal
/// Entry line may optionally reference one. Cost centers are never hard-deleted; use
/// <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/cost-centers")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CostCentersController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCostCentersQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new cost center. The code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateCostCenterCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a cost center.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetCostCenterActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetActiveRequest(bool IsActive);
}
