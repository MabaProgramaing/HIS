using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.ApproveLeaveRequest;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.CancelLeaveRequest;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.CreateLeaveRequest;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.RejectLeaveRequest;
using GreenLand.Application.Features.Hr.LeaveRequests.Queries.GetLeaveRequestById;
using GreenLand.Application.Features.Hr.LeaveRequests.Queries.ListLeaveRequestApprovals;
using GreenLand.Application.Features.Hr.LeaveRequests.Queries.ListLeaveRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/leave-requests")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class LeaveRequestsController(ISender sender) : ControllerBase
{
    public sealed record DecisionRequest(Guid ApproverId, string? Comments);

    public sealed record RejectRequest(Guid ApproverId, string Reason);

    public sealed record CancelRequest(string? Reason);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] LeaveRequestStatus? status,
        [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListLeaveRequestsQuery(employeeId, status, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetLeaveRequestByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/approvals")]
    public async Task<IActionResult> ListApprovals(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLeaveRequestApprovalsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateLeaveRequestCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveLeaveRequestCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectLeaveRequestCommand(id, request.ApproverId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelLeaveRequestCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
