using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.MedicationAdministrations.Commands;
using GreenLand.Application.Features.Emr.MedicationAdministrations.Queries;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Application.Features.Emr.MedicationAdministrations.Queries.GetDueMedicationWorklist;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/mar")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class MedicationAdministrationsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Schedule(ScheduleMedicationAdministrationCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/given")]
    public async Task<IActionResult> RecordGiven(Guid id, [FromBody] RecordGivenRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new RecordAdministrationGivenCommand(id, request.Notes), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/not-given")]
    public async Task<IActionResult> RecordNotGiven(Guid id, [FromBody] RecordNotGivenRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new RecordAdministrationNotGivenCommand(
            id, request.Status, request.Reason, request.ReasonItemId, request.Notes), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Supersedes a recorded administration with a new one (HIS-205). The original is never rewritten; the
    /// correction starts Scheduled, so record its outcome through the given/not-given actions above.
    /// </summary>
    [HttpPost("{id:guid}/corrections")]
    public async Task<IActionResult> Correct(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new CorrectMedicationAdministrationCommand(id), cancellationToken)).ToActionResult(this);

    [HttpGet("due-worklist")]
    public async Task<IActionResult> GetDueWorklist([FromQuery] int lookaheadMinutes, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetDueMedicationWorklistQuery(lookaheadMinutes == 0 ? 60 : lookaheadMinutes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, [FromQuery] MedicationAdministrationStatus? status, CancellationToken cancellationToken)
        => (await sender.Send(new ListMedicationAdministrationsForPatientQuery(patientId, status), cancellationToken)).ToActionResult(this);
}

public sealed record RecordGivenRequest(string? Notes = null);

public sealed record RecordNotGivenRequest(
    MedicationAdministrationStatus Status, string? Reason = null, Guid? ReasonItemId = null, string? Notes = null);
