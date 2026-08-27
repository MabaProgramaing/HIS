using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Consents.Commands;
using GreenLand.Application.Features.Emr.Consents.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/consents")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ConsentsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Capture(CaptureConsentCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new WithdrawConsentCommand(id), cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListConsentsForPatientQuery(patientId), cancellationToken)).ToActionResult(this);
}
