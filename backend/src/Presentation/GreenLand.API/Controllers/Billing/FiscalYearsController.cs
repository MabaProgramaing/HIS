using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.FiscalPeriods.Commands.CloseFiscalPeriod;
using GreenLand.Application.Features.Billing.FiscalPeriods.Commands.CreateFiscalPeriod;
using GreenLand.Application.Features.Billing.FiscalPeriods.Commands.LockFiscalPeriod;
using GreenLand.Application.Features.Billing.FiscalPeriods.Commands.ReopenFiscalPeriod;
using GreenLand.Application.Features.Billing.FiscalPeriods.Commands.SoftCloseFiscalPeriod;
using GreenLand.Application.Features.Billing.FiscalPeriods.Queries.ListFiscalPeriods;
using GreenLand.Application.Features.Billing.FiscalYears.Commands.CloseFiscalYear;
using GreenLand.Application.Features.Billing.FiscalYears.Commands.CreateFiscalYear;
using GreenLand.Application.Features.Billing.FiscalYears.Commands.LockFiscalYear;
using GreenLand.Application.Features.Billing.FiscalYears.Commands.ReopenFiscalYear;
using GreenLand.Application.Features.Billing.FiscalYears.Queries.ListFiscalYears;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages fiscal years and the fiscal periods within them -- the calendar a Journal Entry must
/// post into. Closing/locking a year or period blocks new postings against it (spec §4); reopening
/// is a distinct, high-privilege, audited action.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/fiscal-years")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class FiscalYearsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListFiscalYearsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new fiscal year. The fiscal year code must be unique.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateFiscalYearCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Closes a fiscal year (spec §117 Year-End Closing). If the year has any Revenue or
    /// Expense activity, first posts one Closing Journal Entry -- Dr every Revenue account/Cr every
    /// Expense account to zero them, and a Dr/Cr plug against the caller-chosen Retained Earnings
    /// account for the difference -- before blocking new postings against any of its periods.</summary>
    [HttpPut("{id:guid}/close")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Close(Guid id, [FromBody] CloseFiscalYearRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseFiscalYearCommand(id, request.RetainedEarningsAccountId, request.ClosingEntryDate), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record CloseFiscalYearRequest(Guid RetainedEarningsAccountId, DateOnly ClosingEntryDate);

    /// <summary>Locks a closed fiscal year, permanently preventing it from being reopened.</summary>
    [HttpPut("{id:guid}/lock")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Lock(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LockFiscalYearCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Reopens a closed fiscal year. High-privilege, audited action (spec §4).</summary>
    [HttpPut("{id:guid}/reopen")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Reopen(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReopenFiscalYearCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists the fiscal periods within a fiscal year.</summary>
    [HttpGet("{fiscalYearId:guid}/periods")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListPeriods(Guid fiscalYearId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListFiscalPeriodsQuery(fiscalYearId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new fiscal period within a fiscal year.</summary>
    [HttpPost("{fiscalYearId:guid}/periods")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CreatePeriod(Guid fiscalYearId, [FromBody] CreateFiscalPeriodRequest request, CancellationToken cancellationToken)
    {
        var command = new CreateFiscalPeriodCommand(fiscalYearId, request.Name, request.StartDate, request.EndDate);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Soft-closes a fiscal period, blocking new transactions while still allowing adjustments.</summary>
    [HttpPut("{fiscalYearId:guid}/periods/{periodId:guid}/soft-close")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SoftClosePeriod(Guid fiscalYearId, Guid periodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SoftCloseFiscalPeriodCommand(periodId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Closes a fiscal period, blocking new postings against it.</summary>
    [HttpPut("{fiscalYearId:guid}/periods/{periodId:guid}/close")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ClosePeriod(Guid fiscalYearId, Guid periodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseFiscalPeriodCommand(periodId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Locks a closed fiscal period, permanently preventing it from being reopened.</summary>
    [HttpPut("{fiscalYearId:guid}/periods/{periodId:guid}/lock")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> LockPeriod(Guid fiscalYearId, Guid periodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LockFiscalPeriodCommand(periodId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Reopens a closed fiscal period. High-privilege, audited action (spec §4).</summary>
    [HttpPut("{fiscalYearId:guid}/periods/{periodId:guid}/reopen")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ReopenPeriod(Guid fiscalYearId, Guid periodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReopenFiscalPeriodCommand(periodId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record CreateFiscalPeriodRequest(string Name, DateOnly StartDate, DateOnly EndDate);
}
