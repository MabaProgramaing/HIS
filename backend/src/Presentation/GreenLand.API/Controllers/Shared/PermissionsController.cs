using GreenLand.API.Extensions;
using GreenLand.Application.Features.Shared.Roles.Queries.ListPermissions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Shared;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/permissions")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PermissionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPermissionsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
