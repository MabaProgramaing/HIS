using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Discharge;
using GreenLand.Application.Features.Pharmacy.Reconciliation;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Pharmacist medication reconciliation at a care transition (spec §29; HIS-095): where the history
/// came from, what happens to each medicine, and the discrepancies that go back to the prescriber.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/reconciliation")]
public sealed class PharmacyReconciliationController(ISender sender) : ControllerBase
{
    /// <summary>The reviews still open, the ones with unanswered questions first.</summary>
    [HttpGet("worklist")]
    public async Task<IActionResult> Worklist(
        [FromQuery] MedicationTransitionType? transitionType,
        [FromQuery] bool openOnly = true,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ReconciliationWorklistQuery(transitionType, openOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Every reconciliation this patient has been through.</summary>
    [HttpGet("patients/{patientId:guid}")]
    public async Task<IActionResult> ForPatient(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PatientReconciliationHistoryQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records where the medication history came from and how far it can be trusted.</summary>
    [HttpPost("{id:guid}/history")]
    public async Task<IActionResult> RecordHistory(Guid id, HistoryRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordMedicationHistoryCommand(id, request.Source, request.Confidence, request.Notes), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Records what happens to one medicine, raising the prescriber's question where there is one.</summary>
    [HttpPost("items/{itemId:guid}/decision")]
    public async Task<IActionResult> Decide(Guid itemId, DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DecideReconciliationItemCommand(itemId, request.Action, request.ReasonItemId, request.Notes, request.Question),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Signs the review off. Refused while a medicine still waits on the prescriber.</summary>
    [HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteReconciliationReviewCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record HistoryRequest(
        MedicationHistorySource Source, MedicationHistoryConfidence Confidence, string? Notes);

    public sealed record DecisionRequest(
        ReconciliationAction Action, Guid? ReasonItemId, string? Notes, string? Question);
}

/// <summary>
/// Discharge medication (spec §30; HIS-095): the take-home supply, and the status discharge planning
/// reads before it says a patient can go.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/discharge")]
public sealed class PharmacyDischargeController(ISender sender) : ControllerBase
{
    /// <summary>Who is waiting on pharmacy to go home.</summary>
    [HttpGet("board")]
    public async Task<IActionResult> Board(
        [FromQuery] Guid? wardId, [FromQuery] bool unreadyOnly = true, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new DischargeBoardQuery(wardId, unreadyOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("plans/{id:guid}")]
    public async Task<IActionResult> Plan(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DischargePlanQuery(PlanId: id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The take-home plans for one patient — what the patient profile shows.</summary>
    [HttpGet("patients/{patientId:guid}")]
    public async Task<IActionResult> ForPatient(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DischargePlanQuery(PatientId: patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("plans/{id:guid}/lines")]
    public async Task<IActionResult> AddLine(Guid id, AddLineRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddDischargeLineCommand(
                id, request.MedicationDisplay, request.QuantityToSupply, request.DaysSupply,
                request.MedicationOrderId, request.PharmacyOrderId),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpDelete("lines/{lineId:guid}")]
    public async Task<IActionResult> RemoveLine(Guid lineId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveDischargeLineCommand(lineId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records a take-home medicine as bagged, labelled and handed over.</summary>
    [HttpPost("lines/{lineId:guid}/supply")]
    public async Task<IActionResult> Supply(Guid lineId, SupplyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SupplyDischargeLineCommand(
                lineId, request.DispenseId, request.CounselingRecordId, request.LabelPrinted, request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record AddLineRequest(
        string MedicationDisplay,
        decimal QuantityToSupply,
        int? DaysSupply,
        Guid? MedicationOrderId,
        Guid? PharmacyOrderId);

    public sealed record SupplyRequest(
        Guid? DispenseId, Guid? CounselingRecordId, bool LabelPrinted, string? Notes);
}
