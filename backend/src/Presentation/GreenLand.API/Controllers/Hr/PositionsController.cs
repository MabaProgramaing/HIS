using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Positions.Commands.AbolishPosition;
using GreenLand.Application.Features.Hr.Positions.Commands.CreatePosition;
using GreenLand.Application.Features.Hr.Positions.Commands.FreezePosition;
using GreenLand.Application.Features.Hr.Positions.Commands.SetPositionActive;
using GreenLand.Application.Features.Hr.Positions.Commands.UnfreezePosition;
using GreenLand.Application.Features.Hr.Positions.Commands.UpdatePosition;
using GreenLand.Application.Features.Hr.Positions.Queries.GetPositionById;
using GreenLand.Application.Features.Hr.Positions.Queries.ListPositions;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/positions")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PositionsController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? facilityId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] PositionStatus? status,
        [FromQuery] string? search,
        [FromQuery] bool includeInactive,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListPositionsQuery(
            facilityId, orgUnitId, status, search, includeInactive, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPositionByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreatePositionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePositionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/freeze")]
    public async Task<IActionResult> Freeze(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FreezePositionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/unfreeze")]
    public async Task<IActionResult> Unfreeze(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UnfreezePositionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/abolish")]
    public async Task<IActionResult> Abolish(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AbolishPositionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPositionActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
