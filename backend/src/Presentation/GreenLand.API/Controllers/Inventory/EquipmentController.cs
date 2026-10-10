using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Equipment;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Non-consumable equipment, tracked one physical unit at a time.
///
/// A consumable is counted: forty boxes of gloves is one fact about a quantity. A device is
/// identified: six NuStep machines are six things with six serials, six rooms, six custodians and
/// six service histories, and "six" is almost never what anyone asks about them. So this is a
/// register of units, not a balance.
///
/// The money is elsewhere on purpose. Depreciation, impairment, revaluation and disposal belong to
/// Billing's Fixed Asset Register, which already does all four, and a unit carries only the id of
/// its register row — nullable, because a dumbbell is tracked and never capitalised, donated kit has
/// no cost to depreciate, and a loaned demonstrator belongs to somebody else. Nothing here returns
/// an acquisition cost: a biomedical technician needs the machine's record without it.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/equipment")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class EquipmentController(ISender sender) : ControllerBase
{
    /// <summary>
    /// The register, filtered the way people ask: what is in this ward, what is this person holding,
    /// what is out of service, what comes off warranty soon.
    /// </summary>
    /// <remarks>
    /// Retired and scrapped units are hidden unless <paramref name="includeClosed"/> or an explicit
    /// status is given. Lost units are always shown — a device nobody can find is an open question,
    /// and hiding it is how a machine stops being looked for.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? itemId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] Guid? roomId,
        [FromQuery] Guid? custodianUserId,
        [FromQuery] EquipmentStatus? status,
        [FromQuery] int? warrantyExpiringWithinDays,
        [FromQuery] string? search,
        [FromQuery] bool includeClosed = false,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new ListEquipmentUnitsQuery(
                itemId, orgUnitId, roomId, custodianUserId, status, warrantyExpiringWithinDays,
                search, includeClosed),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEquipmentUnitQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// What the scanner calls. Separate from the id lookup because a tag is what is physically on the
    /// machine and an id is written down nowhere.
    /// </summary>
    [HttpGet("by-tag/{assetTag}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetByTag(string assetTag, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEquipmentUnitByTagQuery(assetTag), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Registers one physical unit. Omit the asset tag to have one issued; supply it when the sticker
    /// already exists, which it usually does on equipment that arrived labelled.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Register(
        RegisterEquipmentUnitCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>
    /// Corrects the details. Not the tag — that is stuck to the machine — and not the status, which
    /// moves through its own endpoint so that retiring something always stamps a date.
    /// </summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateEquipmentUnitRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateEquipmentUnitCommand(
                id, request.SerialNumber, request.WarrantyExpiresOn, request.CommissionedOn,
                request.SupplierId, request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ChangeStatus(
        Guid id, [FromBody] ChangeEquipmentStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ChangeEquipmentStatusCommand(id, request.Status, request.Reason), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Every spell this device has spent somewhere, newest first.</summary>
    [HttpGet("{id:guid}/assignments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAssignments(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListEquipmentAssignmentsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Moves it: closes whatever assignment is open and opens a new one, in one transaction. The
    /// transfer <i>is</i> that pair, which is why there is no endpoint to edit an assignment.
    /// </summary>
    [HttpPost("{id:guid}/assign")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Assign(
        Guid id, [FromBody] AssignEquipmentUnitRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AssignEquipmentUnitCommand(
                id, request.OrgUnitId, request.RoomId, request.CustodianUserId, request.Reason),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Hands it back: closes the open assignment and leaves it assigned to nobody.</summary>
    [HttpPost("{id:guid}/release")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Release(
        Guid id, [FromBody] ReleaseEquipmentUnitRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReleaseEquipmentUnitCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Links this unit to the Fixed Asset Register row it is capitalised as.
    /// </summary>
    /// <remarks>
    /// Links only; it posts nothing. Creating a fixed asset posts nothing either — the acquisition is
    /// assumed already recorded by whatever paid for it. Use this when the register row exists
    /// already; converting a purchase into both at once is a separate workflow, because whether the
    /// cost is already on the asset account or still sitting in inventory depends on which document
    /// brought the machine in.
    /// </remarks>
    [HttpPost("{id:guid}/capitalise")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Capitalise(
        Guid id, [FromBody] CapitaliseEquipmentUnitRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CapitaliseEquipmentUnitCommand(id, request.FixedAssetId), cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record UpdateEquipmentUnitRequest(
        string? SerialNumber,
        DateOnly? WarrantyExpiresOn,
        DateOnly? CommissionedOn,
        Guid? SupplierId,
        string? Notes);

    public sealed record ChangeEquipmentStatusRequest(EquipmentStatus Status, string? Reason = null);

    public sealed record AssignEquipmentUnitRequest(
        Guid? OrgUnitId = null,
        Guid? RoomId = null,
        Guid? CustodianUserId = null,
        string? Reason = null);

    public sealed record ReleaseEquipmentUnitRequest(string? Reason = null);

    public sealed record CapitaliseEquipmentUnitRequest(Guid FixedAssetId);
}
