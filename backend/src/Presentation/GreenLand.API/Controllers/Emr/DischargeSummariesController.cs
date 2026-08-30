using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.DischargeSummaries.Commands;
using GreenLand.Application.Features.Emr.DischargeSummaries.Queries;
using GreenLand.Application.Features.Emr.DischargeSummaries.Queries.GetDraftDischargeSummaryWorklist;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/discharge-summaries")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class DischargeSummariesController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateDischargeSummaryCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateDischargeSummaryRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new UpdateDischargeSummaryCommand(
            id, request.AdmissionReason, request.AdmissionDiagnosisText, request.FinalDiagnosisId,
            request.FinalDiagnosisText, request.RelevantHistory, request.KeyFindings, request.ProceduresSummary,
            request.SurgerySummary, request.LaboratorySummary, request.RadiologySummary, request.HospitalCourse,
            request.ConditionAtDischarge, request.DischargeMedications, request.FollowUpInstructions,
            request.Diet, request.Activity, request.WarningSigns), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/finalize")]
    public async Task<IActionResult> Finalize(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new FinalizeDischargeSummaryCommand(id), cancellationToken)).ToActionResult(this);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new GetDischargeSummaryQuery(id), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/submit-for-review")]
    public async Task<IActionResult> SubmitForReview(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitDischargeSummaryForReviewCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/return-for-changes")]
    public async Task<IActionResult> ReturnForChanges(
        Guid id, [FromBody] ReturnForChangesRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReturnDischargeSummaryForChangesCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/amendments")]
    public async Task<IActionResult> Amend(Guid id, [FromBody] AmendDischargeSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AmendDischargeSummaryCommand(id, request.Amendment, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("draft-worklist")]
    public async Task<IActionResult> GetDraftWorklist(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDraftDischargeSummaryWorklistQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListDischargeSummariesForPatientQuery(patientId), cancellationToken)).ToActionResult(this);
}

public sealed record UpdateDischargeSummaryRequest(
    string? AdmissionReason,
    string? AdmissionDiagnosisText,
    Guid? FinalDiagnosisId,
    string? FinalDiagnosisText,
    string? RelevantHistory,
    string? KeyFindings,
    string? ProceduresSummary,
    string? SurgerySummary,
    string? LaboratorySummary,
    string? RadiologySummary,
    string? HospitalCourse,
    string? ConditionAtDischarge,
    string? DischargeMedications,
    string? FollowUpInstructions,
    string? Diet,
    string? Activity,
    string? WarningSigns);

public sealed record ReturnForChangesRequest(string Reason);

public sealed record AmendDischargeSummaryRequest(string Amendment, string Reason);
