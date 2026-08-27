using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.CancelCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.CreateCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.RejectCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.ReviseCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.SubmitCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Queries.GetCompensationChangeRequestById;
using GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequestApprovals;
using GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/compensation-change-requests")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class CompensationChangeRequestsController(ISender sender) : ControllerBase
{
    public sealed record DecisionRequest(Guid ApproverId, string? Comments);

    public sealed record RejectRequest(Guid ApproverId, string Reason);

    public sealed record CancelRequest(string? Reason);

    public sealed record ReviseRequest(decimal ProposedSalary, DateOnly EffectiveDate, string? Justification, decimal? PerformanceScore, decimal? DepartmentBudgetAmount);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] CompensationRequestStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListCompensationChangeRequestsQuery(employeeId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCompensationChangeRequestByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/approvals")]
    public async Task<IActionResult> ListApprovals(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCompensationChangeRequestApprovalsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateCompensationChangeRequestCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/revise")]
    public async Task<IActionResult> Revise(Guid id, [FromBody] ReviseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ReviseCompensationChangeRequestCommand(id, request.ProposedSalary, request.EffectiveDate, request.Justification, request.PerformanceScore, request.DepartmentBudgetAmount),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitCompensationChangeRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveCompensationChangeRequestCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectCompensationChangeRequestCommand(id, request.ApproverId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelCompensationChangeRequestCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
