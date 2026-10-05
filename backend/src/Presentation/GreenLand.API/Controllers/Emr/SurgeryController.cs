using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Surgery.Commands;
using GreenLand.Application.Features.Emr.Surgery.Queries;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/surgery")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class SurgeryController(ISender sender) : ControllerBase
{
    [HttpGet("theatre-list")]
    public async Task<IActionResult> GetTheatreList(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTheatreListQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSurgeryCasesForPatientQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSurgeryCaseByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Book(BookSurgeryCaseCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/pre-operative")]
    public async Task<IActionResult> RecordPreOperative(
        Guid id, [FromBody] RecordPreOperativeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordPreOperativeCommand(
                id, request.ConsentId, request.SafetyChecklistCompleted, request.PreOperativeAssessment,
                request.AsaClassificationItemId, request.AsaClassification, request.PreOperativeRisks),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/start")]
    public async Task<IActionResult> Start(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartSurgeryCaseCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/intra-operative")]
    public async Task<IActionResult> RecordIntraOperative(
        Guid id, [FromBody] RecordIntraOperativeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordIntraOperativeCommand(
                id, request.PerformedProcedureDefinitionId, request.PerformedProcedureName, request.OperativeFindings,
                request.ImplantsUsed, request.MaterialsUsed, request.EstimatedBloodLoss, request.IntraOperativeComplications,
                request.EstimatedBloodLossMl),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/recovery")]
    public async Task<IActionResult> MoveToRecovery(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MoveSurgeryCaseToRecoveryCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/post-operative")]
    public async Task<IActionResult> RecordPostOperative(
        Guid id, [FromBody] RecordPostOperativeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordPostOperativeCommand(
                id, request.PostOperativeDiagnosisId, request.PostOperativeDiagnosisText, request.RecoveryNotes,
                request.PostOperativeInstructions, request.Outcome, request.OperativeReport),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/sign-report")]
    public async Task<IActionResult> SignReport(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SignOperativeReportCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelSurgeryCaseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelSurgeryCaseCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    // --- Anaesthesia (spec §30) --------------------------------------------

    [HttpGet("{id:guid}/anaesthesia")]
    public async Task<IActionResult> GetAnaesthesia(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAnaesthesiaRecordForCaseQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/anaesthesia")]
    public async Task<IActionResult> StartAnaesthesiaAssessment(
        Guid id, [FromBody] StartAnaesthesiaAssessmentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new StartAnaesthesiaAssessmentCommand(
                id, request.AnaesthesiaType, request.AsaClassificationItemId, request.AsaClassification,
                request.AirwayAssessmentItemId, request.AirwayAssessment, request.RelevantHistory,
                request.FastingStatus, request.AnaesthesiaPlan, request.IdentifiedRisks),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("anaesthesia/{recordId:guid}")]
    public async Task<IActionResult> UpdateAnaesthesiaAssessment(
        Guid recordId, [FromBody] UpdateAnaesthesiaAssessmentCommand command, CancellationToken cancellationToken)
    {
        if (recordId != command.AnaesthesiaRecordId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("anaesthesia/{recordId:guid}/begin")]
    public async Task<IActionResult> BeginAnaesthesia(
        Guid recordId, [FromBody] BeginAnaesthesiaRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new BeginAnaesthesiaCommand(recordId, request.MonitoringUsed), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("anaesthesia/{recordId:guid}/events")]
    public async Task<IActionResult> LogAnaesthesiaEvent(
        Guid recordId, [FromBody] LogAnaesthesiaEventRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new LogAnaesthesiaEventCommand(
                recordId, request.EventType, request.OccurredAt, request.Description, request.MedicationDefinitionId,
                request.Dose, request.Route, request.HeartRate, request.SystolicBloodPressure,
                request.DiastolicBloodPressure, request.OxygenSaturation,
                request.DoseValue, request.DoseUnitItemId, request.RouteItemId),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("anaesthesia/{recordId:guid}/complete")]
    public async Task<IActionResult> CompleteAnaesthesia(
        Guid recordId, [FromBody] CompleteAnaesthesiaRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CompleteAnaesthesiaCommand(recordId, request.RecoveryNotes, request.AldreteScore, request.PostAnaestheticInstructions),
            cancellationToken);

        return result.ToActionResult(this);
    }
}

public sealed record RecordPreOperativeRequest(
    Guid? ConsentId,
    bool SafetyChecklistCompleted,
    string? PreOperativeAssessment,
    Guid? AsaClassificationItemId,
    string? AsaClassification,
    string? PreOperativeRisks);

public sealed record RecordIntraOperativeRequest(
    Guid? PerformedProcedureDefinitionId,
    string? PerformedProcedureName,
    string? OperativeFindings,
    string? ImplantsUsed,
    string? MaterialsUsed,
    string? EstimatedBloodLoss,
    string? IntraOperativeComplications,
    int? EstimatedBloodLossMl = null);

public sealed record RecordPostOperativeRequest(
    Guid? PostOperativeDiagnosisId,
    string? PostOperativeDiagnosisText,
    string? RecoveryNotes,
    string? PostOperativeInstructions,
    ProcedureOutcome? Outcome,
    string? OperativeReport);

public sealed record CancelSurgeryCaseRequest(string Reason);

public sealed record StartAnaesthesiaAssessmentRequest(
    AnaesthesiaType AnaesthesiaType,
    Guid? AsaClassificationItemId,
    string? AsaClassification,
    Guid? AirwayAssessmentItemId,
    string? AirwayAssessment,
    string? RelevantHistory,
    string? FastingStatus,
    string? AnaesthesiaPlan,
    string? IdentifiedRisks);

public sealed record BeginAnaesthesiaRequest(string? MonitoringUsed);

public sealed record LogAnaesthesiaEventRequest(
    AnaesthesiaEventType EventType,
    DateTimeOffset OccurredAt,
    string Description,
    Guid? MedicationDefinitionId,
    string? Dose,
    string? Route,
    int? HeartRate,
    int? SystolicBloodPressure,
    int? DiastolicBloodPressure,
    decimal? OxygenSaturation,
    decimal? DoseValue = null,
    Guid? DoseUnitItemId = null,
    Guid? RouteItemId = null);

public sealed record CompleteAnaesthesiaRequest(string? RecoveryNotes, int? AldreteScore, string? PostAnaestheticInstructions);
