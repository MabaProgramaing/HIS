using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.ApproveAttendanceAdjustment;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.CreateAttendanceAdjustmentRequest;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.RejectAttendanceAdjustment;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.GetAttendanceAdjustmentRequestById;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.ListAttendanceAdjustmentApprovals;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.ListAttendanceAdjustmentRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/attendance-adjustments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AttendanceAdjustmentsController(ISender sender) : ControllerBase
{
    public sealed record DecisionRequest(Guid ApproverId, string? Comments);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId,
        [FromQuery] AttendanceAdjustmentStatus? status,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListAttendanceAdjustmentRequestsQuery(employeeId, status, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAttendanceAdjustmentRequestByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/approvals")]
    public async Task<IActionResult> ListApprovals(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAttendanceAdjustmentApprovalsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateAttendanceAdjustmentRequestCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveAttendanceAdjustmentCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectAttendanceAdjustmentCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }
}
