using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Roles.Commands.CreateRole;
using GreenLand.Application.Features.Shared.Roles.Commands.DeleteRole;
using GreenLand.Application.Features.Shared.Roles.Commands.UpdateRole;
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
    public sealed record UpdateRoleRequest(string Name, string Description, IReadOnlyList<string> PermissionCodes);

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
    public async Task<IActionResult> List(
        [FromQuery] int pageNumber, [FromQuery] int pageSize, [FromQuery] string? search,
        [FromQuery] DeletedFilter deletedFilter, [FromQuery] string? nameFilter, [FromQuery] string? descriptionFilter,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ListRolesQuery(pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize, search, deletedFilter, nameFilter, descriptionFilter),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRoleByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateRoleCommand(id, request.Name, request.Description, request.PermissionCodes), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteRoleCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
