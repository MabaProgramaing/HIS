using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.ApproveShiftSwapRequest;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CancelShiftSwapRequest;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CreateShiftSwapRequest;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.RejectShiftSwapRequest;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Queries.GetShiftSwapRequestById;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Queries.ListShiftSwapRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/shift-marketplace")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ShiftMarketplaceController(ISender sender) : ControllerBase
{
    public sealed record DecisionRequest(Guid DecidedByEmployeeId, string? Comments);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? employeeId, [FromQuery] ShiftSwapStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListShiftSwapRequestsQuery(employeeId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetShiftSwapRequestByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateShiftSwapRequestCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveShiftSwapRequestCommand(id, request.DecidedByEmployeeId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectShiftSwapRequestCommand(id, request.DecidedByEmployeeId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelShiftSwapRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
