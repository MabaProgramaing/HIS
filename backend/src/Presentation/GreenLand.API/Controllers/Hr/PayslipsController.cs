using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Payslips.Commands.AddManualPayslipLine;
using GreenLand.Application.Features.Hr.Payslips.Commands.VoidPayslip;
using GreenLand.Application.Features.Hr.Payslips.Queries.GetPayslipById;
using GreenLand.Application.Features.Hr.Payslips.Queries.ListPayslipLines;
using GreenLand.Application.Features.Hr.Payslips.Queries.ListPayslips;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/payslips")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PayslipsController(ISender sender) : ControllerBase
{
    public sealed record ManualLineRequest(Guid PayrollComponentId, decimal Amount, Guid? LeaveTypeId, decimal? EncashedDays);

    public sealed record VoidRequest(string Reason);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? payrollRunId, [FromQuery] Guid? employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayslipsQuery(payrollRunId, employeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPayslipByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/lines")]
    public async Task<IActionResult> ListLines(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayslipLinesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/lines")]
    [Idempotent]
    public async Task<IActionResult> AddManualLine(Guid id, [FromBody] ManualLineRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddManualPayslipLineCommand(id, request.PayrollComponentId, request.Amount, request.LeaveTypeId, request.EncashedDays), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/void")]
    public async Task<IActionResult> Void(Guid id, [FromBody] VoidRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VoidPayslipCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
