using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.OrgUnits.Commands.CreateOrgUnit;
using GreenLand.Application.Features.Hr.OrgUnits.Commands.MoveOrgUnit;
using GreenLand.Application.Features.Hr.OrgUnits.Commands.SetOrgUnitActive;
using GreenLand.Application.Features.Hr.OrgUnits.Commands.SetOrgUnitHead;
using GreenLand.Application.Features.Hr.OrgUnits.Commands.UpdateOrgUnit;
using GreenLand.Application.Features.Hr.OrgUnits.Queries.GetOrgUnitById;
using GreenLand.Application.Features.Hr.OrgUnits.Queries.ListOrgUnitParentHistory;
using GreenLand.Application.Features.Hr.OrgUnits.Queries.ListOrgUnits;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/org-units")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OrgUnitsController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    public sealed record MoveRequest(Guid? NewParentId, DateOnly? EffectiveDate);

    public sealed record SetHeadRequest(Guid? EmployeeId);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid facilityId,
        [FromQuery] Guid? parentId,
        [FromQuery] bool rootsOnly,
        [FromQuery] string? search,
        [FromQuery] bool includeInactive,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListOrgUnitsQuery(
            facilityId, parentId, rootsOnly, search, includeInactive, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 50 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOrgUnitByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateOrgUnitCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateOrgUnitCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/parent")]
    public async Task<IActionResult> Move(Guid id, [FromBody] MoveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MoveOrgUnitCommand(id, request.NewParentId, request.EffectiveDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/parent-history")]
    public async Task<IActionResult> ListParentHistory(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListOrgUnitParentHistoryQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetOrgUnitActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/head")]
    public async Task<IActionResult> SetHead(Guid id, [FromBody] SetHeadRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetOrgUnitHeadCommand(id, request.EmployeeId), cancellationToken);
        return result.ToActionResult(this);
    }
}
