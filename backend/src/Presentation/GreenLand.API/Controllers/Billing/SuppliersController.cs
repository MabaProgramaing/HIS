using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Suppliers.Commands.CreateSupplier;
using GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierCurrency;
using GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierActive;
using GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierProcurementStatus;
using GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierPurchaseLimit;
using GreenLand.Application.Features.Billing.Suppliers.Queries.ListSupplierInvoiceAccuracy;
using GreenLand.Application.Features.Billing.Suppliers.Queries.ListSuppliers;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages AP supplier accounts (spec §14). Suppliers are never hard-deleted; use
/// <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/suppliers")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SuppliersController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSuppliersQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new supplier. The code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateSupplierCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a supplier.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetSupplierActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets, or with a null limit removes, the most that may be owed to a supplier at once (spec §122).</summary>
    [HttpPut("{id:guid}/purchase-limit")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetPurchaseLimit(Guid id, [FromBody] SetPurchaseLimitRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetSupplierPurchaseLimitCommand(id, request.Limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Approves, holds or blacklists a supplier. Holding or blacklisting needs a reason.</summary>
    [HttpPut("{id:guid}/procurement-status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetProcurementStatus(
        Guid id, [FromBody] SetProcurementStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetSupplierProcurementStatusCommand(id, request.Status, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Per supplier: how often invoices agree with what was delivered (spec §123 Invoice Accuracy).</summary>
    [HttpGet("invoice-accuracy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> InvoiceAccuracy(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSupplierInvoiceAccuracyQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets the currency the supplier is invoiced in by default (spec §44), or with null the base currency.</summary>
    [HttpPut("{id:guid}/currency")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetCurrency(Guid id, [FromBody] SetCurrencyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetSupplierCurrencyCommand(id, request.CurrencyCode), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetActiveRequest(bool IsActive);

    public sealed record SetCurrencyRequest(string? CurrencyCode);

    public sealed record SetProcurementStatusRequest(SupplierProcurementStatus Status, string? Reason);

    public sealed record SetPurchaseLimitRequest(decimal? Limit);
}
