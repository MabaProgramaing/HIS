using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Assessments.Commands.RecordAssessment;
using GreenLand.Application.Features.Emr.Assessments.Commands.UpdateAssessment;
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

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAssessmentCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
