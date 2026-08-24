using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Privileges.Commands.CreateClinicalPrivilege;
using GreenLand.Application.Features.Hr.Privileges.Commands.SetClinicalPrivilegeActive;
using GreenLand.Application.Features.Hr.Privileges.Queries.ListClinicalPrivileges;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/clinical-privileges")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ClinicalPrivilegesController(ISender sender) : ControllerBase
{
    public sealed record ActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListClinicalPrivilegesQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateClinicalPrivilegeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] ActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetClinicalPrivilegeActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
