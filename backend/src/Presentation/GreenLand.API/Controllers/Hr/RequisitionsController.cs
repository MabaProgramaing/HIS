using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Requisitions.Commands.ApproveRequisitionStage;
using GreenLand.Application.Features.Hr.Requisitions.Commands.CancelRequisition;
using GreenLand.Application.Features.Hr.Requisitions.Commands.CreateRequisition;
using GreenLand.Application.Features.Hr.Requisitions.Commands.PublishRequisition;
using GreenLand.Application.Features.Hr.Requisitions.Commands.PutRequisitionOnHold;
using GreenLand.Application.Features.Hr.Requisitions.Commands.RejectRequisition;
using GreenLand.Application.Features.Hr.Requisitions.Commands.ResumeRequisition;
using GreenLand.Application.Features.Hr.Requisitions.Commands.SubmitRequisitionForApproval;
using GreenLand.Application.Features.Hr.Requisitions.Commands.UpdateRequisition;
using GreenLand.Application.Features.Hr.Requisitions.Queries.GetRequisitionById;
using GreenLand.Application.Features.Hr.Requisitions.Queries.ListRequisitionApprovals;
using GreenLand.Application.Features.Hr.Requisitions.Queries.ListRequisitions;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/requisitions")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class RequisitionsController(ISender sender) : ControllerBase
{
    public sealed record ApprovalRequest(Guid ApproverId, string? Comments);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] RequisitionStatus? status,
        [FromQuery] Guid? hiringManagerId,
        [FromQuery] Guid? recruiterId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListRequisitionsQuery(status, hiringManagerId, recruiterId, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRequisitionByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/approvals")]
    public async Task<IActionResult> Approvals(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRequisitionApprovalsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateRequisitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRequisitionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitRequisitionForApprovalCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApprovalRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveRequisitionStageCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] ApprovalRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectRequisitionCommand(id, request.ApproverId, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishRequisitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/hold")]
    public async Task<IActionResult> Hold(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PutRequisitionOnHoldCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/resume")]
    public async Task<IActionResult> Resume(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResumeRequisitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelRequisitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
