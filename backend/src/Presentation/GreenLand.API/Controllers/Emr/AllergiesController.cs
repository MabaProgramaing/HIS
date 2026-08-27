using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Allergies.Commands.ChangeAllergyStatus;
using GreenLand.Application.Features.Emr.Allergies.Commands.RecordAllergy;
using GreenLand.Application.Features.Emr.Allergies.Commands.UpdateAllergyClinicalDetails;
using GreenLand.Application.Features.Emr.Allergies.Queries.ListAllergiesForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/allergies")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AllergiesController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, [FromQuery] AllergyStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAllergiesForPatientQuery(patientId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Record(RecordAllergyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/clinical-details")]
    public async Task<IActionResult> UpdateClinicalDetails(Guid id, [FromBody] UpdateAllergyClinicalDetailsRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateAllergyClinicalDetailsCommand(id, request.ReactionDescription, request.Severity, request.Criticality, request.VerificationStatus, request.Notes);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> ChangeStatus(Guid id, [FromBody] ChangeAllergyStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ChangeAllergyStatusCommand(id, request.Status), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record UpdateAllergyClinicalDetailsRequest(
    string ReactionDescription, AllergySeverity Severity, AllergyCriticality Criticality, AllergyVerificationStatus VerificationStatus, string? Notes);

public sealed record ChangeAllergyStatusRequest(AllergyStatus Status);
