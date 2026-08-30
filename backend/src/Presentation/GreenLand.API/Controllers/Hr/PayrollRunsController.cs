using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.ApprovePayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.CalculatePayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.CancelPayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.CompletePayrollExceptionReview;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.CreatePayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.LockPayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.PostPayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.RejectPayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.ReversePayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.StartPayrollDataCollection;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.SubmitPayrollRunForApproval;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.ValidatePayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Queries.GetPayrollRunById;
using GreenLand.Application.Features.Hr.PayrollRuns.Queries.ListPayrollRunApprovals;
using GreenLand.Application.Features.Hr.PayrollRuns.Queries.ListPayrollRuns;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/payroll-runs")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PayrollRunsController(ISender sender) : ControllerBase
{
    public sealed record DecisionRequest(Guid ApproverId, string? Comments);

    public sealed record RejectRequest(Guid ApproverId, string Reason);

    public sealed record ReasonRequest(string Reason);

    public sealed record ReverseRequest(string ReversalRunNumber, string Reason);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? facilityId, [FromQuery] PayrollRunStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayrollRunsQuery(facilityId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPayrollRunByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/approvals")]
    public async Task<IActionResult> ListApprovals(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayrollRunApprovalsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreatePayrollRunCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/start-data-collection")]
    public async Task<IActionResult> StartDataCollection(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartPayrollDataCollectionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/calculate")]
    [Idempotent]
    public async Task<IActionResult> Calculate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CalculatePayrollRunCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/validate")]
    public async Task<IActionResult> Validate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ValidatePayrollRunCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record CompleteExceptionReviewRequest(bool AcknowledgeExceptions = false);

    [HttpPut("{id:guid}/complete-exception-review")]
    public async Task<IActionResult> CompleteExceptionReview(Guid id, [FromBody] CompleteExceptionReviewRequest? request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompletePayrollExceptionReviewCommand(id, request?.AcknowledgeExceptions ?? false), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit-for-approval")]
    public async Task<IActionResult> SubmitForApproval(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitPayrollRunForApprovalCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApprovePayrollRunCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectPayrollRunCommand(id, request.ApproverId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/lock")]
    public async Task<IActionResult> Lock(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LockPayrollRunCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/post")]
    public async Task<IActionResult> Post(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PostPayrollRunCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] ReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelPayrollRunCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/reverse")]
    [Idempotent]
    public async Task<IActionResult> Reverse(Guid id, [FromBody] ReverseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReversePayrollRunCommand(id, request.ReversalRunNumber, request.Reason), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }
}
