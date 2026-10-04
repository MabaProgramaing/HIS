using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Companies.Commands.CreateCompany;
using GreenLand.Application.Features.Billing.Companies.Commands.SetCompanyActive;
using GreenLand.Application.Features.Billing.Companies.Commands.SetCompanyReportingCurrency;
using GreenLand.Application.Features.Billing.Companies.Queries.ListCompanies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages the company GL accounting dimension (spec §7) -- tagging which legal entity a line belongs to.
/// A Journal Entry line may optionally reference one. Never hard-deleted; use <see cref="SetActive"/>
/// to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/companies")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CompaniesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCompaniesQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new company. The code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateCompanyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a company.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetCompanyActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Every active warehouse with the company whose books its stock is on (spec §47).</summary>
    [HttpGet("warehouses")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Warehouses(CancellationToken cancellationToken) =>
        (await sender.Send(new GreenLand.Application.Features.Billing.Companies.ListWarehouseCompaniesQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Puts a warehouse's stock on a company's books, or on none with null; later inventory postings carry it.</summary>
    [HttpPut("warehouses/{warehouseId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AssignWarehouse(Guid warehouseId, [FromBody] AssignWarehouseRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new GreenLand.Application.Features.Billing.Companies.AssignWarehouseCompanyCommand(warehouseId, request.CompanyId), cancellationToken)).ToActionResult(this);

    /// <summary>Sets, or with a null code clears, the extra currency this company's financial statements are also
    /// shown translated into (spec §44 Reporting Currency).</summary>
    [HttpPut("{id:guid}/reporting-currency")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetReportingCurrency(Guid id, [FromBody] SetReportingCurrencyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetCompanyReportingCurrencyCommand(id, request.CurrencyCode), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetActiveRequest(bool IsActive);

    public sealed record SetReportingCurrencyRequest(string? CurrencyCode);

    public sealed record AssignWarehouseRequest(Guid? CompanyId);
}
