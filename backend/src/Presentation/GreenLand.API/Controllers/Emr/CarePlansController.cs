using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.CarePlans;
using GreenLand.Application.Features.Emr.CarePlans.Commands.CloseCarePlan;
using GreenLand.Application.Features.Emr.CarePlans.Commands.CreateCarePlan;
using GreenLand.Application.Features.Emr.CarePlans.Commands.RecordCarePlanProgress;
using GreenLand.Application.Features.Emr.CarePlans.Queries.ListCarePlansForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/care-plans")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class CarePlansController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId, [FromQuery] CarePlanStatus? status, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListCarePlansForPatientQuery(patientId, status, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateCarePlanCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/progress")]
    public async Task<IActionResult> RecordProgress(Guid id, [FromBody] CarePlanProgressRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordCarePlanProgressCommand(id, request.Progress), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets the plan's measured goal on an outcome instrument (e.g. Berg 45 by a date), or clears it with no instrument.</summary>
    [HttpPut("{id:guid}/outcome-target")]
    public async Task<IActionResult> SetOutcomeTarget(Guid id, [FromBody] CarePlanOutcomeTargetRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SetCarePlanOutcomeTargetCommand(id, request.InstrumentCode, request.TargetScore, request.TargetDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, [FromBody] CloseCarePlanRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseCarePlanCommand(id, request.Status, request.Outcome), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record CarePlanProgressRequest(string Progress);

public sealed record CloseCarePlanRequest(CarePlanStatus Status, string? Outcome);

public sealed record CarePlanOutcomeTargetRequest(string? InstrumentCode, decimal? TargetScore, DateOnly? TargetDate);
