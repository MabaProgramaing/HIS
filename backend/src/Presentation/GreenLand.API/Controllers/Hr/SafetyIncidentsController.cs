using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.CloseSafetyIncident;
using GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.RecordSafetyIncidentActionsTaken;
using GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.RecordSafetyIncidentReturnToWork;
using GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.ReportSafetyIncident;
using GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.StartSafetyIncidentInvestigation;
using GreenLand.Application.Features.Hr.WorkplaceSafety.Queries.GetSafetyIncidentById;
using GreenLand.Application.Features.Hr.WorkplaceSafety.Queries.ListSafetyIncidents;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/safety-incidents")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class SafetyIncidentsController(ISender sender) : ControllerBase
{
    public sealed record StartInvestigationRequest(Guid InvestigatorId);

    public sealed record RecordActionsRequest(string RootCause, string CorrectiveActions, string? PreventiveActions);

    public sealed record ReturnToWorkRequest(DateOnly ReturnToWorkDate);

    public sealed record CloseRequest(string? ClosureNotes);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? facilityId, [FromQuery] SafetyIncidentStatus? status, [FromQuery] SafetyIncidentType? incidentType,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListSafetyIncidentsQuery(facilityId, status, incidentType, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSafetyIncidentByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Report(ReportSafetyIncidentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/start-investigation")]
    public async Task<IActionResult> StartInvestigation(Guid id, [FromBody] StartInvestigationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartSafetyIncidentInvestigationCommand(id, request.InvestigatorId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/record-actions")]
    public async Task<IActionResult> RecordActions(Guid id, [FromBody] RecordActionsRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordSafetyIncidentActionsTakenCommand(id, request.RootCause, request.CorrectiveActions, request.PreventiveActions), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/return-to-work")]
    public async Task<IActionResult> ReturnToWork(Guid id, [FromBody] ReturnToWorkRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordSafetyIncidentReturnToWorkCommand(id, request.ReturnToWorkDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, [FromBody] CloseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseSafetyIncidentCommand(id, request.ClosureNotes), cancellationToken);
        return result.ToActionResult(this);
    }
}
