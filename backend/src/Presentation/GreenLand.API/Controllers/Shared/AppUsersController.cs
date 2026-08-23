using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Shared.AppUsers.Commands.CreateAppUser;
using GreenLand.Application.Features.Shared.AppUsers.Queries.GetAppUserById;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Shared;

[ApiController]
[Route("api/v{version:apiVersion}/app-users")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AppUsersController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateAppUserCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAppUserByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
