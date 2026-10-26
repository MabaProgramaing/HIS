using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.PhysiotherapyAssessments;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

/// <summary>
/// Physiotherapy assessments: an initial assessment and the reassessments that follow it, each written as a
/// draft and signed off; and the fixed reference lists (ranges of motion, muscle groups, reflexes, body regions).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/physio-assessments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PhysiotherapyAssessmentsController(ISender sender) : ControllerBase
{
    [HttpGet("reference")]
    public async Task<IActionResult> Reference(CancellationToken cancellationToken)
        => (await sender.Send(new GetPhysiotherapyReferenceQuery(), cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListPatientPhysiotherapyAssessmentsQuery(patientId), cancellationToken)).ToActionResult(this);

    [HttpPost]
    public async Task<IActionResult> Start(StartPhysiotherapyAssessmentCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Save(Guid id, [FromBody] PhysiotherapyAssessmentContent content, CancellationToken cancellationToken)
        => (await sender.Send(new SavePhysiotherapyAssessmentCommand(id, content), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/finalize")]
    public async Task<IActionResult> Finalize(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new FinalizePhysiotherapyAssessmentCommand(id), cancellationToken)).ToActionResult(this);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Discard(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new DiscardPhysiotherapyAssessmentDraftCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/entered-in-error")]
    public async Task<IActionResult> EnteredInError(Guid id, [FromBody] PhysiotherapyAssessmentEnteredInErrorRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new MarkPhysiotherapyAssessmentEnteredInErrorCommand(id, request.ReasonItemId), cancellationToken)).ToActionResult(this);
}

public sealed record PhysiotherapyAssessmentEnteredInErrorRequest(Guid ReasonItemId);
