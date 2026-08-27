using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Privileges.Commands.ApprovePrivilegeRequestStage;
using GreenLand.Application.Features.Hr.Privileges.Commands.CreatePrivilegeRequest;
using GreenLand.Application.Features.Hr.Privileges.Commands.RejectPrivilegeRequest;
using GreenLand.Application.Features.Hr.Privileges.Commands.SubmitPrivilegeRequestForApproval;
using GreenLand.Application.Features.Hr.Privileges.Commands.WithdrawPrivilegeRequest;
using GreenLand.Application.Features.Hr.Privileges.Queries.GetPrivilegeRequestById;
using GreenLand.Application.Features.Hr.Privileges.Queries.ListPrivilegeApprovals;
using GreenLand.Application.Features.Hr.Privileges.Queries.ListPrivilegeRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/privilege-requests")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PrivilegeRequestsController(ISender sender) : ControllerBase
{
    public sealed record ApprovalRequest(Guid ApproverId, string? Comments, Guid? CommitteeDecisionId = null);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] PrivilegeRequestStatus? status,
        [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListPrivilegeRequestsQuery(employeeId, status, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPrivilegeRequestByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/approvals")]
    public async Task<IActionResult> Approvals(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPrivilegeApprovalsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreatePrivilegeRequestCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitPrivilegeRequestForApprovalCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApprovalRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ApprovePrivilegeRequestStageCommand(id, request.ApproverId, request.Comments, request.CommitteeDecisionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] ApprovalRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectPrivilegeRequestCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new WithdrawPrivilegeRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
