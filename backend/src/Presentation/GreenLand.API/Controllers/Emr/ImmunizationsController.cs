using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Immunizations.Commands.RecordImmunization;
using GreenLand.Application.Features.Emr.Immunizations.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/immunizations")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ImmunizationsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Record(RecordImmunizationCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListImmunizationsForPatientQuery(patientId), cancellationToken)).ToActionResult(this);
}
