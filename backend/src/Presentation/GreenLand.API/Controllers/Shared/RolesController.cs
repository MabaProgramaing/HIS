using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Shared.Roles.Commands.CreateRole;
using GreenLand.Application.Features.Shared.Roles.Queries.GetRoleById;
using GreenLand.Application.Features.Shared.Roles.Queries.ListRoles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Shared;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/roles")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class RolesController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateRoleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ListRolesQuery(pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRoleByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
