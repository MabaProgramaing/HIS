using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Patients.Commands.ClassifyPatientConfidentiality;
using GreenLand.Application.Features.Emr.Patients.Commands.CreatePatient;
using GreenLand.Application.Features.Emr.Patients.Commands.RecordBreakGlassAccess;
using GreenLand.Application.Features.Emr.Patients.Commands.SetPatientStatus;
using GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientDemographics;
using GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientExtendedDemographics;
using GreenLand.Application.Features.Emr.Patients.Queries.FindDuplicateCandidates;
using GreenLand.Application.Features.Emr.Patients.Queries.GetPatientById;
using GreenLand.Application.Features.Emr.Patients.Queries.GetPatientChartContext;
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
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] Guid? diagnosisDefinitionId,
        [FromQuery] string? conditionSearch,
        [FromQuery] EncounterType? encounterType,
        [FromQuery] Guid? departmentItemId,
        [FromQuery] bool admittedOnly,
        [FromQuery] DateOnly? seenSince,
        CancellationToken cancellationToken)
    {
        var query = new SearchPatientsQuery(
            search,
            afterId,
            pageSize == 0 ? 20 : pageSize,
            diagnosisDefinitionId,
            conditionSearch,
            encounterType,
            departmentItemId,
            admittedOnly,
            seenSince);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPatientByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/chart-context")]
    public async Task<IActionResult> GetChartContext(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPatientChartContextQuery(id), cancellationToken);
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

    [HttpPut("{id:guid}/extended-demographics")]
    public async Task<IActionResult> UpdateExtendedDemographics(
        Guid id, [FromBody] UpdatePatientExtendedDemographicsCommand command, CancellationToken cancellationToken)
    {
        if (id != command.PatientId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/deceased")]
    public async Task<IActionResult> MarkDeceased(Guid id, [FromBody] MarkDeceasedRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkPatientDeceasedCommand(id, request.DeceasedAt), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/vip")]
    public async Task<IActionResult> SetVip(Guid id, [FromBody] SetVipRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPatientVipCommand(id, request.IsVip), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/duplicate-candidates")]
    public async Task<IActionResult> FindDuplicateCandidates(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FindDuplicateCandidatesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("duplicate-candidates")]
    public async Task<IActionResult> ProbeDuplicateCandidates(
        [FromQuery] string? nationalId, [FromQuery] string? passportNumber, [FromQuery] string? firstName,
        [FromQuery] string? lastName, [FromQuery] DateOnly? dateOfBirth, [FromQuery] string? phoneNumber,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new FindDuplicateCandidatesQuery(null, nationalId, passportNumber, firstName, lastName, dateOfBirth, phoneNumber),
            cancellationToken);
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

public sealed record MarkDeceasedRequest(DateTimeOffset DeceasedAt);

public sealed record SetVipRequest(bool IsVip);
