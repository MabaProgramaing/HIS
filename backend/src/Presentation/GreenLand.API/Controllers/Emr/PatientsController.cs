using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Patients.Commands.ClassifyPatientConfidentiality;
using GreenLand.Application.Features.Emr.Patients.Commands.CreatePatient;
using GreenLand.Application.Features.Emr.Patients.Commands.RecordBreakGlassAccess;
using GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientDemographics;
using GreenLand.Application.Features.Emr.Patients.Queries.GetPatientById;
using GreenLand.Application.Features.Emr.Patients.Queries.SearchPatients;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/patients")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PatientsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? search, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new SearchPatientsQuery(search, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPatientByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreatePatientCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateDemographics(Guid id, [FromBody] UpdatePatientDemographicsCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/confidentiality")]
    public async Task<IActionResult> ClassifyConfidentiality(Guid id, [FromBody] ClassifyPatientConfidentialityRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ClassifyPatientConfidentialityCommand(id, request.Level), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/break-glass")]
    public async Task<IActionResult> RecordBreakGlassAccess(Guid id, [FromBody] RecordBreakGlassAccessRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordBreakGlassAccessCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record ClassifyPatientConfidentialityRequest(PatientConfidentialityLevel Level);

public sealed record RecordBreakGlassAccessRequest(string Reason);
