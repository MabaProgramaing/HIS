using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.GeneratePayrollBankBatch;
using GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.MarkPayrollBankPaymentLinePaid;
using GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.ReconcilePayrollBankBatch;
using GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.RejectPayrollBankPaymentLine;
using GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.SubmitPayrollBankBatch;
using GreenLand.Application.Features.Hr.PayrollBankPayments.Queries.ListPayrollBankBatches;
using GreenLand.Application.Features.Hr.PayrollBankPayments.Queries.ListPayrollBankPaymentLines;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/payroll-bank-payments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PayrollBankPaymentsController(ISender sender) : ControllerBase
{
    public sealed record GenerateBatchRequest(Guid PayrollRunId, string? BatchNumber, Guid FacilityBankAccountId);

    public sealed record RejectLineRequest(string Reason);

    [HttpGet("batches")]
    public async Task<IActionResult> ListBatches([FromQuery] Guid? payrollRunId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayrollBankBatchesQuery(payrollRunId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("batches/{id:guid}/lines")]
    public async Task<IActionResult> ListLines(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayrollBankPaymentLinesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("batches")]
    [Idempotent]
    public async Task<IActionResult> GenerateBatch(GenerateBatchRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GeneratePayrollBankBatchCommand(request.PayrollRunId, request.BatchNumber, request.FacilityBankAccountId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("batches/{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitPayrollBankBatchCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("batches/{id:guid}/reconcile")]
    public async Task<IActionResult> Reconcile(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReconcilePayrollBankBatchCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("lines/{id:guid}/paid")]
    public async Task<IActionResult> MarkPaid(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkPayrollBankPaymentLinePaidCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("lines/{id:guid}/reject")]
    public async Task<IActionResult> RejectLine(Guid id, [FromBody] RejectLineRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectPayrollBankPaymentLineCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
