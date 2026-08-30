using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.LeaveBalances.Commands.AdjustLeaveBalance;
using GreenLand.Application.Features.Hr.LeaveBalances.Commands.RunLeaveAccrual;
using GreenLand.Application.Features.Hr.LeaveBalances.Commands.SetOpeningLeaveBalance;
using GreenLand.Application.Features.Hr.LeaveBalances.Queries.ListLeaveBalances;
using GreenLand.Application.Features.Hr.LeaveBalances.Queries.ListLeaveLedgerEntries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/leave-balances")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class LeaveBalancesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] Guid? leaveTypeId, [FromQuery] int? policyYear, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLeaveBalancesQuery(employeeId, leaveTypeId, policyYear), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("ledger")]
    public async Task<IActionResult> ListLedger(
        [FromQuery] Guid employeeId, [FromQuery] Guid leaveTypeId, [FromQuery] int policyYear, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLeaveLedgerEntriesQuery(employeeId, leaveTypeId, policyYear), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("adjust")]
    [Idempotent]
    public async Task<IActionResult> Adjust(AdjustLeaveBalanceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("accrue")]
    [Idempotent]
    public async Task<IActionResult> Accrue(RunLeaveAccrualCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("opening-balance")]
    [Idempotent]
    public async Task<IActionResult> SetOpeningBalance(SetOpeningLeaveBalanceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
