using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Assessments.Commands.RecordAssessment;
using GreenLand.Application.Features.Emr.Assessments.Commands.CorrectAssessment;
using GreenLand.Application.Features.Emr.Assessments.Queries.ListAssessmentsForPatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/assessments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AssessmentsController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAssessmentsForPatientQuery(patientId, afterId, pageSize == 0 ? 20 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Record(RecordAssessmentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Corrects an assessment: the original is marked entered in error (coded reason) and the corrected one
    /// replaces it. Recorded assessments are never edited in place.
    /// </summary>
    [HttpPost("{id:guid}/corrections")]
    public async Task<IActionResult> Correct(Guid id, [FromBody] CorrectAssessmentRequest request, CancellationToken cancellationToken)
        => (await sender.Send(
            new CorrectAssessmentCommand(id, request.ReasonItemId, request.Score, request.Interpretation, request.Findings, request.Notes),
            cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/entered-in-error")]
    public async Task<IActionResult> MarkEnteredInError(Guid id, [FromBody] EnteredInErrorRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new MarkAssessmentEnteredInErrorCommand(id, request.ReasonItemId), cancellationToken)).ToActionResult(this);
}

public sealed record CorrectAssessmentRequest(Guid ReasonItemId, decimal? Score, string? Interpretation, string Findings, string? Notes);
