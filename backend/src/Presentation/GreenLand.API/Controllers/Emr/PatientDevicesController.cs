using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.PatientDevices.Commands;
using GreenLand.Application.Features.Emr.PatientDevices.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/devices")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PatientDevicesController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Record(RecordPatientDeviceCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/removal")]
    public async Task<IActionResult> RecordRemoval(Guid id, [FromBody] RecordRemovalRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new RecordDeviceRemovalCommand(id, request.RemovedOn, request.Reason), cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListDevicesForPatientQuery(patientId), cancellationToken)).ToActionResult(this);
}

public sealed record RecordRemovalRequest(DateOnly RemovedOn, string? Reason = null);
