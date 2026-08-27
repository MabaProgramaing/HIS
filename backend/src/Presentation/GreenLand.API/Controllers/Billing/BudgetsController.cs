using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Budgets.Commands.AddBudgetLine;
using GreenLand.Application.Features.Billing.Budgets.Commands.CreateBudget;
using GreenLand.Application.Features.Billing.Budgets.Queries.GetBudgetVsActual;
using GreenLand.Application.Features.Billing.Budgets.Queries.ListBudgetLines;
using GreenLand.Application.Features.Billing.Budgets.Queries.ListBudgets;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages Budgets and their per-account/per-period line items (spec §51-54), and reports Budget
/// vs Actual variance. Budget Control (warning/blocking a transaction that would exceed budget,
/// spec §54) is not part of this slice -- see the Budget vs Actual endpoint's own remarks.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/budgets")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class BudgetsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListBudgetsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new, empty budget for a fiscal year.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateBudgetCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Lists a budget's line items.</summary>
    [HttpGet("{id:guid}/lines")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListLines(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListBudgetLinesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Adds one planned amount for an account (optionally a cost center) in one fiscal
    /// period.</summary>
    [HttpPost("{id:guid}/lines")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddLine(Guid id, [FromBody] AddBudgetLineRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddBudgetLineCommand(id, request.AccountId, request.CostCenterId, request.FiscalPeriodId, request.BudgetedAmount), cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record AddBudgetLineRequest(Guid AccountId, Guid? CostCenterId, Guid FiscalPeriodId, decimal BudgetedAmount);

    /// <summary>Budgeted-to-date vs actual-to-date, per account/cost center, cumulative from the
    /// budget's fiscal-year start through the given period.</summary>
    [HttpGet("{id:guid}/vs-actual")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> VsActual(Guid id, [FromQuery] Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetBudgetVsActualQuery(id, fiscalPeriodId), cancellationToken);
        return result.ToActionResult(this);
    }
}
