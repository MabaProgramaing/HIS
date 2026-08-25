using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.AccessManagement.Commands.LinkEmployeeUserAccount;
using GreenLand.Application.Features.Hr.AccessManagement.Commands.ProvisionEmployeeUserAccount;
using GreenLand.Application.Features.Hr.AccessManagement.Commands.RevokeEmployeeUserAccount;
using GreenLand.Application.Features.Hr.AccessManagement.Commands.UnlinkEmployeeUserAccount;
using GreenLand.Application.Features.Hr.AccessManagement.Queries.GetEmployeeAccessStatus;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Spec §96 Access Management: linking/provisioning/revoking the Identity account behind an employee's ESS/MSS login.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/access-management")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AccessManagementController(ISender sender) : ControllerBase
{
    public sealed record LinkRequest(Guid UserId);

    public sealed record ProvisionRequest(string Username, string Password);

    [HttpGet("employees/{employeeId:guid}/status")]
    public async Task<IActionResult> GetStatus(Guid employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmployeeAccessStatusQuery(employeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("employees/{employeeId:guid}/link")]
    public async Task<IActionResult> Link(Guid employeeId, [FromBody] LinkRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LinkEmployeeUserAccountCommand(employeeId, request.UserId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("employees/{employeeId:guid}/unlink")]
    public async Task<IActionResult> Unlink(Guid employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UnlinkEmployeeUserAccountCommand(employeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("employees/{employeeId:guid}/provision")]
    public async Task<IActionResult> Provision(Guid employeeId, [FromBody] ProvisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ProvisionEmployeeUserAccountCommand(employeeId, request.Username, request.Password), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("employees/{employeeId:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeEmployeeUserAccountCommand(employeeId), cancellationToken);
        return result.ToActionResult(this);
    }
}
