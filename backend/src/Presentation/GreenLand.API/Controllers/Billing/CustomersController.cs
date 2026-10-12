using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Customers.Commands.AssignCustomerGroup;
using GreenLand.Application.Features.Billing.Customers.Commands.LinkCustomerToPatient;
using GreenLand.Application.Features.Billing.Customers.Commands.CreateCustomer;
using GreenLand.Application.Features.Billing.Customers.Commands.SetCustomerCurrency;
using GreenLand.Application.Features.Billing.Customers.Commands.SetCustomerActive;
using GreenLand.Application.Features.Billing.Customers.Queries.ListCustomers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages AR customer accounts (spec §10). Customers are never hard-deleted; use
/// <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/customers")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CustomersController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCustomersQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new customer. The code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateCustomerCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a customer.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetCustomerActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Puts the customer in a customer group, or out of any with a null group.</summary>
    [HttpPut("{id:guid}/group")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AssignGroup(Guid id, [FromBody] AssignGroupRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignCustomerGroupCommand(id, request.CustomerGroupId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets the currency the customer is invoiced in by default (spec §44), or with null the base currency.</summary>
    [HttpPut("{id:guid}/currency")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetCurrency(Guid id, [FromBody] SetCurrencyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetCustomerCurrencyCommand(id, request.CurrencyCode), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Marks the customer as one patient's own account (so that patient's charges are invoiced to it), or clears the mark with null.</summary>
    [HttpPut("{id:guid}/patient")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> LinkPatient(Guid id, [FromBody] LinkPatientRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LinkCustomerToPatientCommand(id, request.PatientId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetActiveRequest(bool IsActive);

    public sealed record LinkPatientRequest(Guid? PatientId);

    public sealed record SetCurrencyRequest(string? CurrencyCode);

    public sealed record AssignGroupRequest(Guid? CustomerGroupId);
}
