using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// The medication concept master (spec §5.1): the clinical definition clinicians and pharmacists
/// select, kept separate from the purchasable product served by <see cref="MedicationProductsController"/>.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/medications")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class MedicationConceptsController(ISender sender) : ControllerBase
{
    /// <summary>Indexed autocomplete over code, both names and synonyms -- never returns the whole catalog (spec §52.1).</summary>
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? search,
        [FromQuery] bool includeInactive,
        [FromQuery] bool? isControlled,
        [FromQuery] Guid? therapeuticClassItemId,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new SearchMedicationConceptsQuery(
            search, includeInactive, isControlled, therapeuticClassItemId, limit == 0 ? 20 : limit);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMedicationConceptQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(SaveMedicationConceptCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = null }, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, SaveMedicationConceptCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = id }, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetMedicationConceptActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}

/// <summary>
/// Pharmaceutical products/SKUs (spec §5.2). Each product carries the Inventory item id that makes
/// it dispensable; the quantity itself always comes from the Inventory ledger.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/products")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class MedicationProductsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? medicationConceptId,
        [FromQuery] string? search,
        [FromQuery] bool? isActive,
        [FromQuery] int limit,
        [FromQuery] Guid? substitutionGroupId,
        CancellationToken cancellationToken)
    {
        var query = new ListMedicationProductsQuery(medicationConceptId, search, isActive, limit == 0 ? 100 : limit, substitutionGroupId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The product a concept is dispensed as by default -- the facility's choice, else the enterprise default, else nothing (spec §5.2).</summary>
    [HttpGet("preferred")]
    public async Task<IActionResult> Preferred(
        [FromQuery] Guid medicationConceptId, [FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPreferredMedicationProductQuery(medicationConceptId, facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The product's unit ladder (stock, package, dispensing, administration) with every conversion factor resolved.</summary>
    [HttpGet("{id:guid}/units")]
    public async Task<IActionResult> Units(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMedicationProductUnitsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Converts a quantity between the product's units and reports what it comes to in stock units -- the same arithmetic a dispense does.</summary>
    [HttpGet("{id:guid}/convert")]
    public async Task<IActionResult> Convert(
        Guid id, [FromQuery] decimal quantity, [FromQuery] Guid? fromUnitOfMeasureId, [FromQuery] Guid? toUnitOfMeasureId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ConvertMedicationQuantityQuery(id, quantity, fromUnitOfMeasureId, toUnitOfMeasureId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMedicationProductQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(SaveMedicationProductCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = null }, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, SaveMedicationProductCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = id }, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetMedicationProductActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Drug-type Inventory items available to back a product -- read-only; the item master stays Inventory-owned.</summary>
    [HttpGet("inventory-items")]
    public async Task<IActionResult> SearchInventoryItems(
        [FromQuery] string? search, [FromQuery] bool includeLinked, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var query = new SearchPharmacyInventoryItemsQuery(search, includeLinked, limit == 0 ? 20 : limit);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Substitution groups -----------------------------------------------------------------

    /// <summary>Reference list of substitution groups for the product form's picker (spec §5.2, §7); searched, never loaded whole.</summary>
    [HttpGet("substitution-groups")]
    public async Task<IActionResult> ListSubstitutionGroups(
        [FromQuery] string? search, [FromQuery] bool includeInactive, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListMedicationSubstitutionGroupsQuery(search, includeInactive, limit == 0 ? 20 : limit), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("substitution-groups")]
    public async Task<IActionResult> CreateSubstitutionGroup(SaveMedicationSubstitutionGroupCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = null }, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("substitution-groups/{id:guid}")]
    public async Task<IActionResult> UpdateSubstitutionGroup(Guid id, SaveMedicationSubstitutionGroupCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = id }, cancellationToken);
        return result.ToActionResult(this);
    }
}
