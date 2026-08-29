using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Barcodes;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Barcodes and label templates (spec §26).
///
/// The point of scanning is that one read identifies the item, the batch and the expiry together. A
/// GS1 DataMatrix carries all three; reading only the product number and asking a nurse to key the
/// batch by hand throws away the part that makes scanning safer than typing.
///
/// An item also carries several codes in practice — a unit GTIN, a carton code, a hospital-printed
/// label — and any of them has to resolve to the same item, with the carton code saying how many units
/// it stands for. Resolution flags a recalled or expired batch rather than resolving it silently: a
/// scan that comes back clean on recalled stock is worse than no scan, because it carries the
/// authority of the machine.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/barcodes")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class BarcodesController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Resolves a scanned string to an item and, where the code carries them, a batch and an expiry.
    /// Returns <c>resolved: false</c> rather than a 404 when the code is unknown — an unrecognised scan
    /// is an ordinary outcome at a scanner, not an error condition.
    /// </summary>
    [HttpGet("resolve")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Resolve([FromQuery] string code, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveScanQuery(code), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists registered codes, primary first.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? itemId,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListItemBarcodesQuery(itemId, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Registers another code for an item. Refused if the code already belongs to a different item —
    /// one code cannot mean two things at a scanner.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Add(AddItemBarcodeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Retires a code without deleting it: history booked against a code the supplier has stopped using
    /// still needs that code to resolve.
    /// </summary>
    [HttpPost("{id:guid}/deactivate")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateItemBarcodeCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists label templates, defaults first within each purpose.</summary>
    [HttpGet("label-templates")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListTemplates(
        [FromQuery] LabelPurpose? purpose,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLabelTemplatesQuery(purpose, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Creates a label layout — which fields it carries and at what size. Not a rendered image:
    /// rendering belongs to the printer driver, and baking a bitmap here would freeze the layout
    /// against every printer the hospital ever buys.
    /// </summary>
    [HttpPost("label-templates")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CreateTemplate(CreateLabelTemplateCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Makes a template the default for its purpose. Defaults are per purpose, not global.</summary>
    [HttpPost("label-templates/{id:guid}/default")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetDefaultTemplate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetDefaultLabelTemplateCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
