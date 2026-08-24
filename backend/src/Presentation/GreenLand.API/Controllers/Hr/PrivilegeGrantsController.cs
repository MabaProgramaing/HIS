using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.Privileges.Commands.ReinstatePrivilege;
using GreenLand.Application.Features.Hr.Privileges.Commands.RevokePrivilege;
using GreenLand.Application.Features.Hr.Privileges.Commands.SuspendPrivilege;
using GreenLand.Application.Features.Hr.Privileges.Queries.ListEmployeePrivileges;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/privilege-grants")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PrivilegeGrantsController(ISender sender) : ControllerBase
{
    public sealed record RevokeRequest(DateOnly RevokedOn);

    [HttpGet]
    public async Task<IActionResult> ListByEmployee([FromQuery] Guid employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListEmployeePrivilegesQuery(employeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SuspendPrivilegeCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reinstate")]
    public async Task<IActionResult> Reinstate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReinstatePrivilegeCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, [FromBody] RevokeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokePrivilegeCommand(id, request.RevokedOn), cancellationToken);
        return result.ToActionResult(this);
    }
}
