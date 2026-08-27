using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.WoundAssessments.Commands.RecordWoundAssessment;
using GreenLand.Application.Features.Emr.WoundAssessments.Queries.ListWoundAssessmentsForPatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/wound-assessments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WoundAssessmentsController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWoundAssessmentsForPatientQuery(patientId, afterId, pageSize == 0 ? 20 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Record(RecordWoundAssessmentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
