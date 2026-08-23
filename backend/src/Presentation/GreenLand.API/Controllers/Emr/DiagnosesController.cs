using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Diagnoses.Commands.AddDiagnosis;
using GreenLand.Application.Features.Emr.Diagnoses.Commands.UpdateDiagnosisStatus;
using GreenLand.Application.Features.Emr.Diagnoses.Queries.ListDiagnosesForEncounter;
using GreenLand.Application.Features.Emr.Diagnoses.Queries.ListDiagnosesForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/diagnoses")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class DiagnosesController(ISender sender) : ControllerBase
{
    [HttpGet("encounter/{encounterId:guid}")]
    public async Task<IActionResult> ListForEncounter(Guid encounterId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListDiagnosesForEncounterQuery(encounterId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListDiagnosesForPatientQuery(patientId, afterId, pageSize == 0 ? 20 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Add(AddDiagnosisCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateDiagnosisStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateDiagnosisStatusCommand(id, request.Status), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record UpdateDiagnosisStatusRequest(DiagnosisStatus Status);
