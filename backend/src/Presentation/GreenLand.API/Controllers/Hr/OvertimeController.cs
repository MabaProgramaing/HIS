using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Overtime.Commands.ApproveOvertimeRequest;
using GreenLand.Application.Features.Hr.Overtime.Commands.CreateOvertimeRequest;
using GreenLand.Application.Features.Hr.Overtime.Commands.RejectOvertimeRequest;
using GreenLand.Application.Features.Hr.Overtime.Commands.ValidateOvertimeRequest;
using GreenLand.Application.Features.Hr.Overtime.Queries.GetOvertimeRequestById;
using GreenLand.Application.Features.Hr.Overtime.Queries.ListOvertimeRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/overtime")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OvertimeController(ISender sender) : ControllerBase
{
    public sealed record DecisionRequest(Guid ApproverId, string? Comments);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? employeeId, [FromQuery] OvertimeStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListOvertimeRequestsQuery(employeeId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOvertimeRequestByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateOvertimeRequestCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveOvertimeRequestCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectOvertimeRequestCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/validate")]
    public async Task<IActionResult> Validate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ValidateOvertimeRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
