using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddFamilyHistoryEntry;
using GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddPastMedicalHistoryEntry;
using GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddSocialHistoryEntry;
using GreenLand.Application.Features.Emr.MedicalHistory.Queries.GetMedicalHistoryForPatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/medical-history")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class MedicalHistoryController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> GetForPatient(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMedicalHistoryForPatientQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("past-medical")]
    public async Task<IActionResult> AddPastMedical(AddPastMedicalHistoryEntryCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("family")]
    public async Task<IActionResult> AddFamily(AddFamilyHistoryEntryCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("social")]
    public async Task<IActionResult> AddSocial(AddSocialHistoryEntryCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
