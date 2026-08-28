using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToTeam;
using GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToTerritory;
using GreenLand.Application.Features.Billing.Salespeople.Commands.CreateCommissionRule;
using GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesperson;
using GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesTarget;
using GreenLand.Application.Features.Billing.Salespeople.Commands.SetSalespersonActive;
using GreenLand.Application.Features.Billing.Salespeople.Queries.GetSalespersonPerformance;
using GreenLand.Application.Features.Billing.Salespeople.Queries.GetTargetAchievement;
using GreenLand.Application.Features.Billing.Salespeople.Queries.ListCommissionRules;
using GreenLand.Application.Features.Billing.Salespeople.Queries.ListSalespeople;
using GreenLand.Application.Features.Billing.Salespeople.Queries.ListSalesTargets;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages salespeople and their commission/performance reporting (spec §19 Sales Representatives).
/// Salespeople are never hard-deleted; use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/salespeople")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SalespeopleController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSalespeopleQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new salesperson with a flat commission percentage.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateSalespersonCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a salesperson.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetSalespersonActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetActiveRequest(bool IsActive);

    /// <summary>Assigns (or, with a null body value, clears) which sales territory this salesperson
    /// belongs to.</summary>
    [HttpPut("{id:guid}/territory")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AssignTerritory(Guid id, [FromBody] AssignTerritoryRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignSalespersonToTerritoryCommand(id, request.SalesTerritoryId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AssignTerritoryRequest(Guid? SalesTerritoryId);

    /// <summary>Assigns (or, with a null body value, clears) which sales team this salesperson
    /// belongs to.</summary>
    [HttpPut("{id:guid}/team")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AssignTeam(Guid id, [FromBody] AssignTeamRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignSalespersonToTeamCommand(id, request.SalesTeamId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AssignTeamRequest(Guid? SalesTeamId);

    /// <summary>Revenue and commission for one salesperson in one fiscal period -- the sum of every
    /// invoice attributed to them that has actually posted.</summary>
    [HttpGet("{id:guid}/performance")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetPerformance(Guid id, [FromQuery] Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSalespersonPerformanceQuery(id, fiscalPeriodId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists every sales target set for this salesperson.</summary>
    [HttpGet("{id:guid}/targets")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListTargets(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSalesTargetsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets this salesperson's revenue target for one fiscal period.</summary>
    [HttpPost("{id:guid}/targets")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CreateTarget(Guid id, [FromBody] CreateSalesTargetRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateSalesTargetCommand(id, request.FiscalPeriodId, request.TargetAmount), cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record CreateSalesTargetRequest(Guid FiscalPeriodId, decimal TargetAmount);

    /// <summary>Compares this salesperson's target against their actual revenue for the same
    /// fiscal period.</summary>
    [HttpGet("{id:guid}/target-achievement")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetTargetAchievement(Guid id, [FromQuery] Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTargetAchievementQuery(id, fiscalPeriodId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists this salesperson's commission tiers, lowest threshold first.</summary>
    [HttpGet("{id:guid}/commission-rules")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListCommissionRules(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCommissionRulesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Adds a commission tier: revenue at or above <c>minimumRevenue</c> uses this rate
    /// instead of the salesperson's own flat rate, once this is their highest-qualifying tier.</summary>
    [HttpPost("{id:guid}/commission-rules")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CreateCommissionRule(Guid id, [FromBody] CreateCommissionRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateCommissionRuleCommand(id, request.MinimumRevenue, request.CommissionPercentage), cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record CreateCommissionRuleRequest(decimal MinimumRevenue, decimal CommissionPercentage);
}
