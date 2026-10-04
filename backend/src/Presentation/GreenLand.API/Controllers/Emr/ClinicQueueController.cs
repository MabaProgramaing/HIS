using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Queue;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

/// <summary>The clinics' waiting queues: walk-ins, calling patients in, and the waiting-room screen.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/queue")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ClinicQueueController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] Guid? departmentItemId, [FromQuery] Guid? providerId, [FromQuery] bool includeFinished, CancellationToken cancellationToken)
        => (await sender.Send(new GetClinicQueueQuery(departmentItemId, providerId, includeFinished), cancellationToken)).ToActionResult(this);

    [HttpGet("display")]
    public async Task<IActionResult> Display([FromQuery] Guid? departmentItemId, CancellationToken cancellationToken)
        => (await sender.Send(new GetQueueDisplayQuery(departmentItemId), cancellationToken)).ToActionResult(this);

    [HttpPost("walk-ins")]
    public async Task<IActionResult> AddWalkIn(AddWalkInCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPost("call-next")]
    public async Task<IActionResult> CallNext(CallNextPatientCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/{queueAction}")]
    public async Task<IActionResult> Update(Guid id, ClinicQueueAction queueAction, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] UpdateQueueEntryRequest? request, CancellationToken cancellationToken)
        => (await sender.Send(
            new UpdateQueueEntryCommand(id, queueAction, request?.RoomItemId, request?.EncounterId, request?.Priority), cancellationToken)).ToActionResult(this);
}

public sealed record UpdateQueueEntryRequest(Guid? RoomItemId = null, Guid? EncounterId = null, ClinicQueuePriority? Priority = null);
