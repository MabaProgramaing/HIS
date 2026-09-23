using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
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
    [Idempotent]
    public async Task<IActionResult> Save(SaveFormulaCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("versions")]
    [Idempotent]
    public async Task<IActionResult> SaveVersion(SaveFormulaVersionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("versions/{versionId:guid}/publish")]
    [Idempotent]
    public async Task<IActionResult> PublishVersion(Guid versionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishFormulaVersionCommand(versionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("versions/{versionId:guid}/retire")]
    [Idempotent]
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

    /// <summary>
    /// Releases a preparation. A hazardous one must carry the confirmed double-check dimensions --
    /// drug, dose, patient, diluent, concentration and calculated volume (spec §35).
    /// </summary>
    [HttpPost("preparations/{id:guid}/release")]
    public async Task<IActionResult> Release(
        Guid id, [FromBody] ReleasePreparationRequest? request, CancellationToken cancellationToken)
    {
        var command = new ReleasePreparationCommand(id, request?.ConfirmedChecks, request?.CheckNotes);
        var result = await sender.Send(command, cancellationToken);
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

public sealed record ReleasePreparationRequest(
    IReadOnlyList<PreparationCheckDimension>? ConfirmedChecks,
    string? CheckNotes);

/// <summary>
/// The hazardous and nutrition layer over a compounding order (spec §35, §36): the patient parameters
/// a batch is dosed against, the containment checklist, and the structured nutrition components with
/// the totals the governed configuration makes of them.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/compounding")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PreparationSafetyController(ISender sender) : ControllerBase
{
    [HttpGet("orders/{compoundingOrderId:guid}/parameters")]
    public async Task<IActionResult> GetParameters(Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPreparationClinicalContextQuery(compoundingOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The chart values available to import, with the time each was taken.</summary>
    [HttpGet("patients/{patientId:guid}/chart-parameters")]
    public async Task<IActionResult> ChartParameters(
        Guid patientId, [FromQuery] int labLimit, CancellationToken cancellationToken)
    {
        var query = new GetChartParametersQuery(patientId, labLimit == 0 ? 10 : labLimit);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("orders/{compoundingOrderId:guid}/parameters")]
    public async Task<IActionResult> SaveParameters(
        Guid compoundingOrderId, [FromBody] PreparationParametersRequest request, CancellationToken cancellationToken)
    {
        var command = new RecordPreparationParametersCommand(
            compoundingOrderId, request.HeightCm, request.WeightKg, request.MeasuredAt, request.SourceVitalSignsId,
            request.BodySurfaceAreaM2, request.BsaFormulaItemId, request.LabValues ?? [], request.Notes);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("orders/{compoundingOrderId:guid}/parameters/verify")]
    public async Task<IActionResult> VerifyParameters(Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VerifyPreparationParametersCommand(compoundingOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("orders/{compoundingOrderId:guid}/safety-checks")]
    public async Task<IActionResult> SafetyChecks(Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPreparationSafetyChecksQuery(compoundingOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("safety-checks/{id:guid}")]
    public async Task<IActionResult> AnswerSafetyCheck(
        Guid id, [FromBody] SafetyCheckAnswerRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AnswerSafetyCheckCommand(id, request.Status, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("orders/{compoundingOrderId:guid}/nutrition")]
    public async Task<IActionResult> Nutrition(Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetNutritionOrderQuery(compoundingOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("orders/{compoundingOrderId:guid}/nutrition")]
    public async Task<IActionResult> SaveNutrition(
        Guid compoundingOrderId, [FromBody] NutritionComponentsRequest request, CancellationToken cancellationToken)
    {
        var command = new SaveNutritionComponentsCommand(compoundingOrderId, request.Components);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>What the governed hard limits make of this bag, and why any of them could not be applied.</summary>
    [HttpGet("orders/{compoundingOrderId:guid}/nutrition/safety")]
    public async Task<IActionResult> NutritionSafety(Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new NutritionSafetyQuery(compoundingOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Which vein the bag is for. An osmolarity ceiling cannot be applied without it — the same number
    /// is routine centrally and causes thrombophlebitis peripherally.
    /// </summary>
    [HttpPut("orders/{compoundingOrderId:guid}/nutrition/access-route")]
    public async Task<IActionResult> SetNutritionAccessRoute(
        Guid compoundingOrderId, [FromBody] NutritionAccessRouteRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SetNutritionAccessRouteCommand(compoundingOrderId, request.AccessRoute), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The configured hard limits.</summary>
    [HttpGet("nutrition-limits")]
    public async Task<IActionResult> NutritionLimits([FromQuery] bool? isActive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListNutritionSafetyLimitsQuery(isActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets one hard limit. Governance: these numbers decide whether a bag may be made at all.</summary>
    [HttpPost("nutrition-limits")]
    public async Task<IActionResult> SaveNutritionLimit(
        SaveNutritionSafetyLimitCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("nutrition-limits/{id:guid}/active")]
    public async Task<IActionResult> SetNutritionLimitActive(
        Guid id, [FromBody] ActiveStateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetNutritionSafetyLimitActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("nutrition-profiles")]
    public async Task<IActionResult> NutritionProfiles([FromQuery] bool? isActive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListNutritionProfilesQuery(isActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("nutrition-profiles")]
    public async Task<IActionResult> SaveNutritionProfile(
        SaveNutritionProfileCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("nutrition-profiles/{id:guid}/active")]
    public async Task<IActionResult> SetNutritionProfileActive(
        Guid id, [FromBody] ActiveStateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetNutritionProfileActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record NutritionAccessRouteRequest(GreenLand.Domain.Entities.Pharmacy.NutritionAccessRoute? AccessRoute);

public sealed record PreparationParametersRequest(
    decimal? HeightCm,
    decimal? WeightKg,
    DateTimeOffset? MeasuredAt,
    Guid? SourceVitalSignsId,
    decimal? BodySurfaceAreaM2,
    Guid? BsaFormulaItemId,
    IReadOnlyList<PreparationLabValueInput>? LabValues,
    string? Notes);

public sealed record SafetyCheckAnswerRequest(SafetyCheckStatus Status, string? Notes);

public sealed record NutritionComponentsRequest(IReadOnlyList<NutritionComponentInput> Components);

public sealed record ActiveStateRequest(bool IsActive);
