using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.PhysiotherapyAssessments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

/// <summary>The physiotherapy assessment taken when a visit is opened (one per visit).</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/physiotherapy-assessments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PhysiotherapyAssessmentsController(ISender sender) : ControllerBase
{
    [HttpGet("encounter/{encounterId:guid}")]
    public async Task<IActionResult> ForEncounter(Guid encounterId, CancellationToken cancellationToken)
        => (await sender.Send(new GetPhysiotherapyAssessmentQuery(encounterId), cancellationToken)).ToActionResult(this);

    [HttpPost]
    public async Task<IActionResult> Record(RecordPhysiotherapyAssessmentCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);
}
