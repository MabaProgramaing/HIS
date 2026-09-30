using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.ApproveEmployeeLoan;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.CancelEmployeeLoan;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.CreateEmployeeLoan;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.DisburseEmployeeLoan;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.RejectEmployeeLoan;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.GetEmployeeLoanById;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.ListEmployeeLoans;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.ListLoanLedgerEntries;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/employee-loans")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EmployeeLoansController(ISender sender) : ControllerBase
{
    public sealed record ApproveRequest(Guid ApproverId);

    public sealed record ReasonRequest(string Reason);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] LoanStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListEmployeeLoansQuery(employeeId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmployeeLoanByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/ledger")]
    public async Task<IActionResult> ListLedger(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLoanLedgerEntriesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateEmployeeLoanCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveEmployeeLoanCommand(id, request.ApproverId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] ReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectEmployeeLoanCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/disburse")]
    public async Task<IActionResult> Disburse(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DisburseEmployeeLoanCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] ReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelEmployeeLoanCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
