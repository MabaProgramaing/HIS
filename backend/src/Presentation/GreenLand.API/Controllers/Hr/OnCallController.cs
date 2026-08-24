using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallActivation;
using GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallAssignment;
using GreenLand.Application.Features.Hr.OnCall.Commands.RecordOnCallArrival;
using GreenLand.Application.Features.Hr.OnCall.Commands.RecordOnCallResponse;
using GreenLand.Application.Features.Hr.OnCall.Queries.ListOnCallActivations;
using GreenLand.Application.Features.Hr.OnCall.Queries.ListOnCallAssignments;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/on-call")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OnCallController(ISender sender) : ControllerBase
{
    public sealed record CreateActivationRequest(DateTimeOffset CallTime);

    public sealed record RecordResponseRequest(DateTimeOffset ResponseTime);

    public sealed record RecordArrivalRequest(DateTimeOffset ArrivalTime, int? WorkDurationMinutes, decimal? Allowance);

    [HttpPost("assignments")]
    [Idempotent]
    public async Task<IActionResult> CreateAssignment(CreateOnCallAssignmentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("assignments")]
    public async Task<IActionResult> ListAssignments(
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] DateOnly dateFrom,
        [FromQuery] DateOnly dateTo,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListOnCallAssignmentsQuery(employeeId, orgUnitId, dateFrom, dateTo), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("assignments/{assignmentId:guid}/activations")]
    [Idempotent]
    public async Task<IActionResult> CreateActivation(Guid assignmentId, [FromBody] CreateActivationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateOnCallActivationCommand(assignmentId, request.CallTime), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("assignments/{assignmentId:guid}/activations")]
    public async Task<IActionResult> ListActivations(Guid assignmentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListOnCallActivationsQuery(assignmentId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("activations/{activationId:guid}/response")]
    public async Task<IActionResult> RecordResponse(Guid activationId, [FromBody] RecordResponseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordOnCallResponseCommand(activationId, request.ResponseTime), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("activations/{activationId:guid}/arrival")]
    public async Task<IActionResult> RecordArrival(Guid activationId, [FromBody] RecordArrivalRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordOnCallArrivalCommand(activationId, request.ArrivalTime, request.WorkDurationMinutes, request.Allowance), cancellationToken);
        return result.ToActionResult(this);
    }
}
