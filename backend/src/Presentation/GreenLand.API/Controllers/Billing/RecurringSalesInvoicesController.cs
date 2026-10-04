using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.RecurringInvoices;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>Sales invoices raised on a schedule (spec §82). Due occurrences are raised nightly by Hangfire, once each
/// however often generation runs (spec §164); <see cref="GenerateDue"/> runs it on demand.</summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/recurring-invoices")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class RecurringSalesInvoicesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await sender.Send(new ListRecurringSalesInvoicesQuery(), cancellationToken)).ToActionResult(this);

    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateRecurringSalesInvoiceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRecurringSalesInvoiceCommand command, CancellationToken cancellationToken) =>
        (await sender.Send(command with { Id = id }, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetRecurringSalesInvoiceActiveCommand(id, request.Active), cancellationToken)).ToActionResult(this);

    [HttpPost("generate-due")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GenerateDue(CancellationToken cancellationToken) =>
        (await sender.Send(new GenerateDueRecurringSalesInvoicesCommand(), cancellationToken)).ToActionResult(this);

    public sealed record SetActiveRequest(bool Active);
}
