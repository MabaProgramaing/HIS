using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Committees.Commands.AddCommitteeMember;
using GreenLand.Application.Features.Hr.Committees.Commands.CancelCommitteeMeeting;
using GreenLand.Application.Features.Hr.Committees.Commands.CreateCommittee;
using GreenLand.Application.Features.Hr.Committees.Commands.DeactivateCommittee;
using GreenLand.Application.Features.Hr.Committees.Commands.DeactivateCommitteeMember;
using GreenLand.Application.Features.Hr.Committees.Commands.HoldCommitteeMeeting;
using GreenLand.Application.Features.Hr.Committees.Commands.RecordCommitteeDecision;
using GreenLand.Application.Features.Hr.Committees.Commands.RecordMeetingAttendance;
using GreenLand.Application.Features.Hr.Committees.Commands.ScheduleCommitteeMeeting;
using GreenLand.Application.Features.Hr.Committees.Queries.GetCommitteeById;
using GreenLand.Application.Features.Hr.Committees.Queries.GetCommitteeMeetingById;
using GreenLand.Application.Features.Hr.Committees.Queries.ListCommitteeDecisions;
using GreenLand.Application.Features.Hr.Committees.Queries.ListCommitteeMeetings;
using GreenLand.Application.Features.Hr.Committees.Queries.ListCommittees;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Committee Management + Meeting Decisions (spec §207/§208).</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/committees")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class CommitteesController(ISender sender) : ControllerBase
{
    public sealed record RecordAttendanceRequest(IReadOnlyList<Guid> EmployeeIds);

    public sealed record RecordDecisionRequest(
        string CaseReferenceType, Guid CaseReferenceId, string DecisionSummary, CommitteeDecisionOutcome DecisionOutcome, Guid RecordedByEmployeeId);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] bool? isActive, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCommitteesQuery(isActive, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCommitteeByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateCommitteeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("{committeeId:guid}/members")]
    [Idempotent]
    public async Task<IActionResult> AddMember(Guid committeeId, [FromBody] AddCommitteeMemberCommand command, CancellationToken cancellationToken)
    {
        if (committeeId != command.CommitteeId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = committeeId, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("members/{memberId:guid}/deactivate")]
    public async Task<IActionResult> DeactivateMember(Guid memberId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateCommitteeMemberCommand(memberId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateCommitteeCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("meetings")]
    public async Task<IActionResult> ListMeetings(
        [FromQuery] Guid? committeeId, [FromQuery] CommitteeMeetingStatus? status,
        [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListCommitteeMeetingsQuery(committeeId, status, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("meetings/{id:guid}")]
    public async Task<IActionResult> GetMeetingById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCommitteeMeetingByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{committeeId:guid}/meetings")]
    [Idempotent]
    public async Task<IActionResult> ScheduleMeeting(Guid committeeId, [FromBody] ScheduleCommitteeMeetingCommand command, CancellationToken cancellationToken)
    {
        if (committeeId != command.CommitteeId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetMeetingById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("meetings/{meetingId:guid}/attendance")]
    public async Task<IActionResult> RecordAttendance(Guid meetingId, [FromBody] RecordAttendanceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordMeetingAttendanceCommand(meetingId, request.EmployeeIds), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("meetings/{meetingId:guid}/hold")]
    public async Task<IActionResult> HoldMeeting(Guid meetingId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new HoldCommitteeMeetingCommand(meetingId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("meetings/{meetingId:guid}/cancel")]
    public async Task<IActionResult> CancelMeeting(Guid meetingId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelCommitteeMeetingCommand(meetingId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("meetings/{meetingId:guid}/decisions")]
    [Idempotent]
    public async Task<IActionResult> RecordDecision(Guid meetingId, [FromBody] RecordDecisionRequest request, CancellationToken cancellationToken)
    {
        var command = new RecordCommitteeDecisionCommand(
            meetingId, request.CaseReferenceType, request.CaseReferenceId, request.DecisionSummary, request.DecisionOutcome, request.RecordedByEmployeeId);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("decisions")]
    public async Task<IActionResult> ListDecisions(
        [FromQuery] Guid? committeeMeetingId, [FromQuery] string? caseReferenceType, [FromQuery] Guid? caseReferenceId,
        [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListCommitteeDecisionsQuery(
            committeeMeetingId, caseReferenceType, caseReferenceId, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
