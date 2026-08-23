using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.LinkAnatomicalFindingDiagnosis;
using GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.RecordAnatomicalFinding;
using GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.UpdateAnatomicalFindingStatus;
using GreenLand.Application.Features.Emr.AnatomicalFindings.Queries.GetAnatomicalFindingById;
using GreenLand.Application.Features.Emr.AnatomicalFindings.Queries.ListAnatomicalFindingsForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/anatomical-findings")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AnatomicalFindingsController(ISender sender) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAnatomicalFindingByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId,
        [FromQuery] Guid? anatomicalStructureId,
        [FromQuery] FindingClinicalStatus? clinicalStatus,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ListAnatomicalFindingsForPatientQuery(patientId, anatomicalStructureId, clinicalStatus), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Record(RecordAnatomicalFindingCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateAnatomicalFindingStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateAnatomicalFindingStatusCommand(id, request.Status, request.ResolutionDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/diagnoses")]
    public async Task<IActionResult> LinkDiagnoses(Guid id, [FromBody] LinkAnatomicalFindingDiagnosesRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new LinkAnatomicalFindingDiagnosisCommand(id, request.SuspectedDiagnosisId, request.ConfirmedDiagnosisId), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record UpdateAnatomicalFindingStatusRequest(FindingClinicalStatus Status, DateOnly? ResolutionDate);

public sealed record LinkAnatomicalFindingDiagnosesRequest(Guid? SuspectedDiagnosisId, Guid? ConfirmedDiagnosisId);
