using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.AmendClinicalNote;
using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CompleteClinicalNote;
using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CosignClinicalNote;
using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CreateClinicalNoteDraft;
using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.MarkClinicalNoteEnteredInError;
using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.SignClinicalNote;
using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.UpdateClinicalNoteDraft;
using GreenLand.Application.Features.Emr.ClinicalNotes.Queries.GetClinicalNoteById;
using GreenLand.Application.Features.Emr.ClinicalNotes.Queries.ListClinicalNotesForEncounter;
using GreenLand.Application.Features.Emr.ClinicalNotes.Queries.ListClinicalNotesForPatient;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Application.Features.Emr.ClinicalNotes.Queries.GetUnsignedNoteWorklist;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/clinical-notes")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ClinicalNotesController(ISender sender) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetClinicalNoteByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("unsigned-worklist")]
    public async Task<IActionResult> GetUnsignedWorklist(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetUnsignedNoteWorklistQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId,
        [FromQuery] ClinicalNoteType? noteType,
        [FromQuery] ClinicalNoteStatus? status,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListClinicalNotesForPatientQuery(patientId, noteType, status, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("encounter/{encounterId:guid}")]
    public async Task<IActionResult> ListForEncounter(Guid encounterId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListClinicalNotesForEncounterQuery(encounterId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> CreateDraft(CreateClinicalNoteDraftCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/draft")]
    public async Task<IActionResult> UpdateDraft(Guid id, [FromBody] UpdateClinicalNoteDraftCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteClinicalNoteCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/sign")]
    public async Task<IActionResult> Sign(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SignClinicalNoteCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cosign")]
    public async Task<IActionResult> Cosign(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CosignClinicalNoteCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/amendments")]
    public async Task<IActionResult> Amend(Guid id, [FromBody] AmendClinicalNoteRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AmendClinicalNoteCommand(id, request.AmendmentType, request.AmendedText, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/entered-in-error")]
    public async Task<IActionResult> MarkEnteredInError(Guid id, [FromBody] MarkEnteredInErrorRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkClinicalNoteEnteredInErrorCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record AmendClinicalNoteRequest(ClinicalNoteAmendmentType AmendmentType, string AmendedText, string Reason);

public sealed record MarkEnteredInErrorRequest(string Reason);
