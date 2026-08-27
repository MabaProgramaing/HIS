using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.WorkAuthorizations.Commands.CreateWorkAuthorization;
using GreenLand.Application.Features.Hr.WorkAuthorizations.Commands.RenewWorkAuthorization;
using GreenLand.Application.Features.Hr.WorkAuthorizations.Commands.RevokeWorkAuthorization;
using GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.GetExpiringWorkAuthorizations;
using GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.GetWorkAuthorizationById;
using GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.ListWorkAuthorizations;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Work Authorizations / Visas for international employees (spec §190).</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/work-authorizations")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkAuthorizationsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId,
        [FromQuery] WorkAuthorizationStatus? status,
        [FromQuery] bool currentVersionOnly,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListWorkAuthorizationsQuery(
            employeeId, status, currentVersionOnly, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("expiring")]
    public async Task<IActionResult> Expiring(
        [FromQuery] int daysAhead, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new GetExpiringWorkAuthorizationsQuery(daysAhead == 0 ? 30 : daysAhead, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkAuthorizationByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateWorkAuthorizationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/renew")]
    [Idempotent]
    public async Task<IActionResult> Renew(Guid id, [FromBody] RenewWorkAuthorizationCommand command, CancellationToken cancellationToken)
    {
        if (id != command.WorkAuthorizationId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeWorkAuthorizationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
