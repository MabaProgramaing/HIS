using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.RecordRetentionCompliance.Queries.ListEmployeeFileRecordsPastRetention;
using GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.CreateRecordRetentionPolicy;
using GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.ReviseRecordRetentionPolicy;
using GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.SetRecordRetentionPolicyActive;
using GreenLand.Application.Features.Hr.RecordRetentionPolicies.Queries.ListRecordRetentionPolicies;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/record-retention-policies")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class RecordRetentionPoliciesController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] RecordRetentionCategory? category, [FromQuery] Guid? facilityId, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRecordRetentionPoliciesQuery(category, facilityId, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateRecordRetentionPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/revise")]
    [Idempotent]
    public async Task<IActionResult> Revise(Guid id, [FromBody] ReviseRecordRetentionPolicyCommand command, CancellationToken cancellationToken)
    {
        if (id != command.PreviousPolicyId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetRecordRetentionPolicyActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("employee-files/past-retention")]
    public async Task<IActionResult> ListEmployeeFilesPastRetention(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListEmployeeFileRecordsPastRetentionQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
