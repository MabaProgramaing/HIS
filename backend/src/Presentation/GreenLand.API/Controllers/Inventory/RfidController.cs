using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Rfid;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// RFID tags and the reads that come off them (spec §26, §35).
///
/// RFID is not a faster barcode, and the endpoints reflect that. A barcode is read once, deliberately,
/// by a person pointing a scanner. A portal reads every tag that passes it, unattended, many times a
/// second — so reads arrive in batches, from machines rather than people, and are recorded as
/// observations rather than as movements.
///
/// The consequence worth stating: <b>a read never moves stock</b>. A portal sees a tag because a
/// trolley went past, because someone carried a box through, or because an over-powered antenna
/// reached through a wall. Posting a transfer for each would fill the ledger with movements that never
/// happened. A read updates where a tag was last seen; deciding that stock actually moved stays with
/// the transfer and picking commands that already exist for it.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/rfid")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class RfidController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Decodes an EPC and says what is registered against it. Returns <c>registered: false</c> rather
    /// than a 404 for an unknown tag — reading a tag nobody registered is an ordinary outcome at a
    /// doorway, and one worth being able to look at.
    /// </summary>
    [HttpGet("resolve")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Resolve([FromQuery] string epc, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveEpcQuery(epc), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists registered tags, most recently assigned first.</summary>
    [HttpGet("tags")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListTags(
        [FromQuery] string? search,
        [FromQuery] Guid? itemId,
        [FromQuery] RfidTagStatus? status,
        [FromQuery] Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRfidTagsQuery(search, itemId, status, warehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Registers a tag. The EPC is decoded once here rather than on every read — a portal generates
    /// thousands of reads an hour against the same handful of tags, and the bits do not change.
    /// </summary>
    [HttpPost("tags")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    [Idempotent]
    public async Task<IActionResult> RegisterTag(
        RegisterRfidTagCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(ListTags), new { version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Binds a tag to the item, lot or serialised unit it is actually on.</summary>
    [HttpPut("tags/{id:guid}/binding")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> BindTag(
        Guid id, [FromBody] BindRfidTagCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Retires a tag. Kept rather than deleted: a retired tag that reappears is information.</summary>
    [HttpPost("tags/{id:guid}/retire")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    [Idempotent]
    public async Task<IActionResult> RetireTag(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RetireRfidTagCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists recent reads, newest first. Capped server-side — a reader estate has no natural end.</summary>
    [HttpGet("reads")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListReads(
        [FromQuery] string? epc,
        [FromQuery] string? readerCode,
        [FromQuery] Guid? warehouseId,
        [FromQuery] bool unknownTagsOnly,
        [FromQuery] int take = 200,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new ListRfidReadsQuery(epc, readerCode, warehouseId, unknownTagsOnly, take), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// Takes a batch of sightings from a reader.
    ///
    /// One bad line never rejects the batch: the reader cannot re-send a single read, so refusing the
    /// whole batch would lose the good ones too. The response counts what was accepted, what was not,
    /// and how many named tags nobody has registered.
    /// </summary>
    [HttpPost("reads")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> IngestReads(
        IngestRfidReadsCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
