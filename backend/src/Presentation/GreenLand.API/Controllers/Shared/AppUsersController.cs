using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Commands.AssignRoleToUser;
using GreenLand.Application.Features.Shared.AppUsers.Commands.CreateAppUser;
using GreenLand.Application.Features.Shared.AppUsers.Commands.RemoveRoleFromUser;
using GreenLand.Application.Features.Shared.AppUsers.Commands.SetAppUserActiveStatus;
using GreenLand.Application.Features.Shared.AppUsers.Commands.UpdateAppUser;
using GreenLand.Application.Features.Shared.AppUsers.Queries.GetAppUserById;
using GreenLand.Application.Features.Shared.AppUsers.Queries.ListAppUsers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Shared;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/app-users")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AppUsersController(ISender sender) : ControllerBase
{
    public sealed record AssignRoleRequest(string RoleName);

    public sealed record UpdateAppUserRequest(string FirstName, string LastName, string Email, string? PhoneNumber);

    public sealed record SetActiveStatusRequest(bool IsActive);

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateAppUserCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int pageNumber, [FromQuery] int pageSize, [FromQuery] string? search,
        [FromQuery] DeletedFilter deletedFilter, [FromQuery] string? usernameFilter, [FromQuery] string? emailFilter,
        [FromQuery] string? rolesFilter, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ListAppUsersQuery(
                pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize, search, deletedFilter,
                usernameFilter, emailFilter, rolesFilter),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAppUserByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateAppUserRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateAppUserCommand(id, request.FirstName, request.LastName, request.Email, request.PhoneNumber), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> SetActiveStatus(Guid id, SetActiveStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetAppUserActiveStatusCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/roles")]
    public async Task<IActionResult> AssignRole(Guid id, AssignRoleRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignRoleToUserCommand(id, request.RoleName), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}/roles/{roleId:guid}")]
    public async Task<IActionResult> RemoveRole(Guid id, Guid roleId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveRoleFromUserCommand(id, roleId), cancellationToken);
        return result.ToActionResult(this);
    }
}
