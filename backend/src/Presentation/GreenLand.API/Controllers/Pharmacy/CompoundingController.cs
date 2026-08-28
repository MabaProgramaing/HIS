using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Compounding;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Master formulas and their versions (spec §33). A published version is immutable — editing a recipe
/// means publishing a new version, so a batch made from an old one still explains itself.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/compounding/formulas")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CompoundingFormulasController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] CompoundingType? compoundingType,
        [FromQuery] bool? isActive,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListFormulasQuery(search, compoundingType, isActive, limit == 0 ? 100 : limit);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetFormulaQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Save(SaveFormulaCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("versions")]
    public async Task<IActionResult> SaveVersion(SaveFormulaVersionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("versions/{versionId:guid}/publish")]
    public async Task<IActionResult> PublishVersion(Guid versionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishFormulaVersionCommand(versionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("versions/{versionId:guid}/retire")]
    public async Task<IActionResult> RetireVersion(Guid versionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RetireFormulaVersionCommand(versionId), cancellationToken);
        return result.ToActionResult(this);
    }
}

/// <summary>
/// The compounding queue and the batches made against it (spec §33, §34). Ingredients are consumed
/// from Inventory through the shared stock gateway, and every batch waits for an independent check by
/// a second pharmacist before it can be dispensed.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/compounding")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CompoundingProductionController(ISender sender) : ControllerBase
{
    [HttpGet("orders")]
    public async Task<IActionResult> ListOrders(
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] CompoundingOrderStatus? status,
        [FromQuery] Guid? patientId,
        [FromQuery] bool openOnly,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListCompoundingOrdersQuery(
            pharmacyLocationId, status, patientId, openOnly, limit == 0 ? 100 : limit);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("orders/{id:guid}")]
    public async Task<IActionResult> GetOrder(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCompoundingOrderQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("orders")]
    public async Task<IActionResult> CreateOrder(CreateCompoundingOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("orders/{id:guid}/cancel")]
    public async Task<IActionResult> CancelOrder(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelCompoundingOrderCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("preparations")]
    public async Task<IActionResult> ListPreparations(
        [FromQuery] Guid? compoundingOrderId,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] PreparationStatus? status,
        [FromQuery] Guid? patientId,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListPreparationsQuery(
            compoundingOrderId, pharmacyLocationId, status, patientId, limit == 0 ? 100 : limit);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("preparations/{id:guid}")]
    public async Task<IActionResult> GetPreparation(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPreparationQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("preparations")]
    public async Task<IActionResult> RecordPreparation(RecordPreparationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("preparations/{id:guid}/release")]
    public async Task<IActionResult> Release(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReleasePreparationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("preparations/{id:guid}/reject")]
    public async Task<IActionResult> Reject(
        Guid id, [FromBody] PreparationDecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectPreparationCommand(id, request.ReasonItemId, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("preparations/{id:guid}/quarantine")]
    public async Task<IActionResult> Quarantine(
        Guid id, [FromBody] PreparationDecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new QuarantinePreparationCommand(id, request.ReasonItemId, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("preparations/{id:guid}/destroy")]
    public async Task<IActionResult> Destroy(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DestroyPreparationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record PreparationDecisionRequest(Guid ReasonItemId, string? Notes);
