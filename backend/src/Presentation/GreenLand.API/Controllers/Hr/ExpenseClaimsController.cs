using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.AddExpenseClaimLine;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.ApproveExpenseClaim;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.CancelExpenseClaim;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.CreateExpenseClaim;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.MarkExpenseClaimReimbursed;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.RejectExpenseClaim;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.RemoveExpenseClaimLine;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.SubmitExpenseClaim;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.UpdateExpenseClaimLine;
using GreenLand.Application.Features.Hr.ExpenseClaims.Queries.GetExpenseClaimById;
using GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaimApprovals;
using GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaimLines;
using GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaims;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/expense-claims")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ExpenseClaimsController(ISender sender) : ControllerBase
{
    public sealed record DecisionRequest(Guid ApproverId, string? Comments);

    public sealed record RejectRequest(Guid ApproverId, string Reason);

    public sealed record CancelRequest(string? Reason);

    public sealed record LineRequest(ExpenseCategory Category, decimal Amount, string Currency, string? Description);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] ExpenseClaimStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListExpenseClaimsQuery(employeeId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetExpenseClaimByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/lines")]
    public async Task<IActionResult> ListLines(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListExpenseClaimLinesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/approvals")]
    public async Task<IActionResult> ListApprovals(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListExpenseClaimApprovalsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateExpenseClaimCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/lines")]
    public async Task<IActionResult> AddLine(Guid id, [FromBody] LineRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AddExpenseClaimLineCommand(id, request.Category, request.Amount, request.Currency, request.Description), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("lines/{lineId:guid}")]
    public async Task<IActionResult> UpdateLine(Guid lineId, [FromBody] LineRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateExpenseClaimLineCommand(lineId, request.Category, request.Amount, request.Currency, request.Description), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("lines/{lineId:guid}")]
    public async Task<IActionResult> RemoveLine(Guid lineId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveExpenseClaimLineCommand(lineId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitExpenseClaimCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveExpenseClaimCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectExpenseClaimCommand(id, request.ApproverId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelExpenseClaimCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reimburse")]
    public async Task<IActionResult> MarkReimbursed(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkExpenseClaimReimbursedCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
