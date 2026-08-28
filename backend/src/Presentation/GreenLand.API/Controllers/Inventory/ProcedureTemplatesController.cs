using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.ProcedureTemplates;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// The standard material list for a clinical procedure — a medical bill of materials. Inventory does
/// not own procedures: the procedure code is a reference to the EMR/OR catalogue. Templates are
/// versioned and published versions are immutable, because a procedure performed under an older
/// protocol must keep resolving to that protocol for audit and cost analysis.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/procedure-templates")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ProcedureTemplatesController(ISender sender) : ControllerBase
{
    /// <summary>Lists templates, optionally filtered by a search term against code or name.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListProcedureTemplatesQuery(search, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets a template with every version and its material lines.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetProcedureTemplateByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a template. Fails if one already exists for this procedure code and department.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateProcedureTemplateCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Starts a new draft version. Only one draft at a time — two concurrent drafts of the same
    /// protocol would make "the next version" ambiguous.
    /// </summary>
    [HttpPost("{id:guid}/versions")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddVersion(Guid id, AddVersionRequest request, CancellationToken cancellationToken)
    {
        var command = new AddProcedureTemplateVersionCommand(id, request.EffectiveDate, request.ChangeSummary);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AddVersionRequest(DateOnly EffectiveDate, string? ChangeSummary);

    /// <summary>Adds a material line to a draft version. Published versions cannot be edited.</summary>
    [HttpPost("{id:guid}/versions/{versionNumber:int}/lines")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddLine(
        Guid id, int versionNumber, AddLineRequest request, CancellationToken cancellationToken)
    {
        var command = new AddProcedureBomLineCommand(
            id, versionNumber, request.ItemId, request.StandardQuantity, request.UomId, request.IsMandatory,
            request.SubstitutePolicy, request.MinimumQuantity, request.MaximumQuantity, request.LogicalKitId, request.Note);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AddLineRequest(
        Guid ItemId,
        decimal StandardQuantity,
        Guid UomId,
        bool IsMandatory,
        GreenLand.Domain.Entities.Inventory.SubstitutePolicy SubstitutePolicy,
        decimal? MinimumQuantity,
        decimal? MaximumQuantity,
        Guid? LogicalKitId,
        string? Note);

    /// <summary>Removes a line from a draft version.</summary>
    [HttpDelete("{id:guid}/versions/{versionNumber:int}/lines/{lineId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RemoveLine(
        Guid id, int versionNumber, Guid lineId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveProcedureBomLineCommand(id, versionNumber, lineId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Freezes a draft as the protocol in force and supersedes the version it replaces. Separately
    /// permissioned from editing: drafting a revised protocol and putting it into clinical use are
    /// different decisions.
    /// </summary>
    [HttpPost("{id:guid}/versions/{versionNumber:int}/publish")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Publish(Guid id, int versionNumber, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishProcedureTemplateVersionCommand(id, versionNumber), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Works out what a planned procedure will consume and whether the store can cover it. Kit lines
    /// are exploded into their components, because the components are what is actually stocked.
    /// Availability is reported twice: what is on the shelf, and what picking would actually release
    /// once expiry, recall, quarantine, and shelf-life rules apply — the shortage is measured against
    /// the latter, since that is what determines whether the case can go ahead.
    /// </summary>
    /// <param name="id">The template to calculate against.</param>
    /// <param name="warehouseId">The store the materials would come from.</param>
    /// <param name="templateVersionNumber">An explicit version; omit to use the current published one.</param>
    /// <param name="asOfDate">Resolves the protocol in force on that date instead of the current one.</param>
    /// <param name="multiplier">Number of cases; defaults to one.</param>
    [HttpGet("{id:guid}/demand")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CalculateDemand(
        Guid id,
        [FromQuery] Guid warehouseId,
        [FromQuery] int? templateVersionNumber,
        [FromQuery] DateOnly? asOfDate,
        [FromQuery] int multiplier,
        CancellationToken cancellationToken)
    {
        var query = new CalculateProcedureMaterialDemandQuery(
            id, warehouseId, templateVersionNumber, asOfDate, multiplier == 0 ? 1 : multiplier);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Holds the procedure's materials so another ward cannot draw the same stock. Every line is
    /// verified before any of them is held: a partially-reserved case is worse than none, because the
    /// surgeon believes the theatre is stocked when only part of it is. Optional components are
    /// skipped by default — holding stock for something the case may not use creates phantom
    /// shortages.
    /// </summary>
    [HttpPost("{id:guid}/reserve")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Reserve(Guid id, ReserveRequest request, CancellationToken cancellationToken)
    {
        var command = new ReserveProcedureMaterialsCommand(
            id, request.WarehouseId, request.TemplateVersionNumber, request.ProcedureReferenceId,
            request.ExpiresAt, request.Multiplier == 0 ? 1 : request.Multiplier, request.MandatoryOnly);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ReserveRequest(
        Guid WarehouseId,
        int? TemplateVersionNumber,
        Guid? ProcedureReferenceId,
        DateTimeOffset? ExpiresAt,
        int Multiplier,
        bool MandatoryOnly);
}

/// <summary>
/// Kits are issued as one line but stocked as components. "Logical" is the operative word: the kit is
/// not itself stocked, so issuing one deducts each component from its own balance and keeps each
/// component's own lot traceability — which a kit stocked as a single SKU would lose.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/logical-kits")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class LogicalKitsController(ISender sender) : ControllerBase
{
    /// <summary>Lists kits with their components.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLogicalKitsQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a kit. Fails if the code is already taken.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateLogicalKitCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(List), new { version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Adds a component to a kit.</summary>
    [HttpPost("{id:guid}/components")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddComponent(Guid id, AddComponentRequest request, CancellationToken cancellationToken)
    {
        var command = new AddKitComponentCommand(
            id, request.ItemId, request.Quantity, request.UomId, request.IsMandatory, request.Note);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AddComponentRequest(Guid ItemId, decimal Quantity, Guid UomId, bool IsMandatory, string? Note);

    /// <summary>Removes a component from a kit.</summary>
    [HttpDelete("{id:guid}/components/{componentId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RemoveComponent(Guid id, Guid componentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveKitComponentCommand(id, componentId), cancellationToken);
        return result.ToActionResult(this);
    }
}
