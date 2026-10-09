using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.NursingTasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

/// <summary>
/// Nursing tasks: work on admitted patients, queued on their ward on the shared task platform, taken by a
/// nurse, completed or cancelled with a reason, and escalated when late (nurse, then the ward's charge nurse).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/nursing-tasks")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class NursingTasksController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListPatientNursingTasksQuery(patientId), cancellationToken)).ToActionResult(this);

    [HttpGet("ward/{wardId:guid}")]
    public async Task<IActionResult> Worklist(Guid wardId, CancellationToken cancellationToken)
        => (await sender.Send(new GetWardNursingWorklistQuery(wardId), cancellationToken)).ToActionResult(this);

    [HttpPost]
    public async Task<IActionResult> Create(CreateNursingTaskCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/claim")]
    public async Task<IActionResult> Claim(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new ClaimNursingTaskCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/assign")]
    public async Task<IActionResult> Assign(Guid id, [FromBody] AssignNursingTaskRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new AssignNursingTaskCommand(id, request.NurseId), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/release")]
    public async Task<IActionResult> Release(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new ReleaseNursingTaskCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] CompleteNursingTaskRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new CompleteNursingTaskCommand(id, request.Note), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelNursingTaskRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new CancelNursingTaskCommand(id, request.ReasonItemId, request.WholeSeries), cancellationToken)).ToActionResult(this);

    [HttpPut("ward/{wardId:guid}/charge")]
    public async Task<IActionResult> TakeCharge(Guid wardId, CancellationToken cancellationToken)
        => (await sender.Send(new TakeWardChargeCommand(wardId), cancellationToken)).ToActionResult(this);

    [HttpDelete("ward/{wardId:guid}/charge")]
    public async Task<IActionResult> ReleaseCharge(Guid wardId, CancellationToken cancellationToken)
        => (await sender.Send(new ReleaseWardChargeCommand(wardId), cancellationToken)).ToActionResult(this);

    [HttpGet("types")]
    public async Task<IActionResult> Types(CancellationToken cancellationToken)
        => (await sender.Send(new ListNursingTaskTypesQuery(), cancellationToken)).ToActionResult(this);

    [HttpPut("types/{taskTypeItemId:guid}/grace")]
    public async Task<IActionResult> SetGrace(Guid taskTypeItemId, [FromBody] SetNursingTaskGraceRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetNursingTaskGraceCommand(taskTypeItemId, request.GraceMinutes), cancellationToken)).ToActionResult(this);
}

public sealed record AssignNursingTaskRequest(Guid NurseId);

public sealed record CompleteNursingTaskRequest(string? Note = null);

public sealed record CancelNursingTaskRequest(Guid ReasonItemId, bool WholeSeries = false);

public sealed record SetNursingTaskGraceRequest(int GraceMinutes);
