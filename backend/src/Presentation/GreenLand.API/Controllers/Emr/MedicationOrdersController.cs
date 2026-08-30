using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.MedicationOrders.Commands.AdvanceMedicationOrderStatus;
using GreenLand.Application.Features.Emr.MedicationOrders.Commands.DiscontinueMedicationOrder;
using GreenLand.Application.Features.Emr.MedicationOrders;
using GreenLand.Application.Features.Emr.MedicationOrders.Commands.PrescribeMedication;
using GreenLand.Application.Features.Emr.MedicationOrders.Queries.GetPharmacyStatusForPatient;
using GreenLand.Application.Features.Emr.MedicationOrders.Queries.ListMedicationOrdersForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/medications")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class MedicationOrdersController(ISender sender) : ControllerBase
{
    /// <summary>What the pharmacy has done with this patient's prescriptions. Read-only.</summary>
    [HttpGet("patient/{patientId:guid}/pharmacy-status")]
    public async Task<IActionResult> GetPharmacyStatus(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPharmacyStatusForPatientQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId, [FromQuery] MedicationOrderStatus? status, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListMedicationOrdersForPatientQuery(patientId, status, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("prescribing-preflight")]
    public async Task<IActionResult> PrescribingPreflight(
        [FromQuery] Guid patientId,
        [FromQuery] Guid? medicationDefinitionId,
        [FromQuery] string medicationName,
        [FromQuery] decimal? doseValue,
        [FromQuery] Guid? doseUnitItemId,
        [FromQuery] MedicationRoute? route,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetPrescribingPreflightQuery(patientId, medicationDefinitionId, medicationName ?? string.Empty, doseValue, doseUnitItemId, route),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Prescribe(PrescribeMedicationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> AdvanceStatus(Guid id, [FromBody] AdvanceMedicationStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AdvanceMedicationOrderStatusCommand(id, request.TargetStatus), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/discontinue")]
    public async Task<IActionResult> Discontinue(Guid id, [FromBody] DiscontinueMedicationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DiscontinueMedicationOrderCommand(id, request.Reason, request.ReasonItemId), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record AdvanceMedicationStatusRequest(MedicationOrderStatus TargetStatus);

public sealed record DiscontinueMedicationRequest(string Reason, Guid? ReasonItemId = null);
