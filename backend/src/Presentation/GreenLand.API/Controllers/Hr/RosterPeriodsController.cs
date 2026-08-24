using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Rostering.Commands.AddRosterEntry;
using GreenLand.Application.Features.Hr.Rostering.Commands.CloseRosterPeriod;
using GreenLand.Application.Features.Hr.Rostering.Commands.CreateRosterPeriod;
using GreenLand.Application.Features.Hr.Rostering.Commands.DetectRosterConflicts;
using GreenLand.Application.Features.Hr.Rostering.Commands.LockRosterPeriod;
using GreenLand.Application.Features.Hr.Rostering.Commands.PublishRosterPeriod;
using GreenLand.Application.Features.Hr.Rostering.Commands.ReassignRosterEntry;
using GreenLand.Application.Features.Hr.Rostering.Commands.RemoveRosterEntry;
using GreenLand.Application.Features.Hr.Rostering.Commands.ResolveRosterConflict;
using GreenLand.Application.Features.Hr.Rostering.Commands.SendRosterPeriodBackToDraft;
using GreenLand.Application.Features.Hr.Rostering.Commands.SubmitRosterPeriodForApproval;
using GreenLand.Application.Features.Hr.Rostering.Commands.SubmitRosterPeriodForReview;
using GreenLand.Application.Features.Hr.Rostering.Queries.GetRosterPeriodById;
using GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterConflicts;
using GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterEntries;
using GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterEntryChangeLogs;
using GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterPeriods;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/roster-periods")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class RosterPeriodsController(ISender sender) : ControllerBase
{
    public sealed record ReassignRequest(Guid? EmployeeId, string? Reason);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? orgUnitId, [FromQuery] RosterPeriodStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRosterPeriodsQuery(orgUnitId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRosterPeriodByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateRosterPeriodCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit-for-review")]
    public async Task<IActionResult> SubmitForReview(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitRosterPeriodForReviewCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit-for-approval")]
    public async Task<IActionResult> SubmitForApproval(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitRosterPeriodForApprovalCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/send-back-to-draft")]
    public async Task<IActionResult> SendBackToDraft(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SendRosterPeriodBackToDraftCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishRosterPeriodCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/lock")]
    public async Task<IActionResult> Lock(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LockRosterPeriodCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseRosterPeriodCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/entries")]
    public async Task<IActionResult> ListEntries(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRosterEntriesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/entries")]
    [Idempotent]
    public async Task<IActionResult> AddEntry(Guid id, [FromBody] AddRosterEntryRequest request, CancellationToken cancellationToken)
    {
        var command = new AddRosterEntryCommand(id, request.EmployeeId, request.ShiftId, request.EntryDate, request.Notes);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("entries/{entryId:guid}/reassign")]
    public async Task<IActionResult> ReassignEntry(Guid entryId, [FromBody] ReassignRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReassignRosterEntryCommand(entryId, request.EmployeeId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("entries/{entryId:guid}")]
    public async Task<IActionResult> RemoveEntry(Guid entryId, [FromQuery] string? reason, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveRosterEntryCommand(entryId, reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("entries/{entryId:guid}/change-log")]
    public async Task<IActionResult> ListEntryChangeLog(Guid entryId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRosterEntryChangeLogsQuery(entryId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/detect-conflicts")]
    [Idempotent]
    public async Task<IActionResult> DetectConflicts(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DetectRosterConflictsCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/conflicts")]
    public async Task<IActionResult> ListConflicts(Guid id, [FromQuery] bool includeResolved, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRosterConflictsQuery(id, includeResolved), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("conflicts/{conflictId:guid}/resolve")]
    public async Task<IActionResult> ResolveConflict(Guid conflictId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveRosterConflictCommand(conflictId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AddRosterEntryRequest(Guid? EmployeeId, Guid ShiftId, DateOnly EntryDate, string? Notes);
}
