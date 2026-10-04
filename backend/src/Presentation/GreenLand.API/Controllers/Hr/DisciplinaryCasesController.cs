using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AcknowledgeDisciplinaryAction;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AddDisciplinaryAction;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ApproveDisciplinaryActionByHr;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.CloseDisciplinaryCase;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.CreateDisciplinaryCase;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.FileDisciplinaryActionAppeal;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.IssueDisciplinaryAction;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.RecordDisciplinaryDecision;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.RejectDisciplinaryActionByHr;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ResolveDisciplinaryActionAppeal;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ScheduleDisciplinaryHearing;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.StartDisciplinaryInvestigation;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.GetDisciplinaryCaseById;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.ListDisciplinaryActions;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.ListDisciplinaryCases;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/disciplinary-cases")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class DisciplinaryCasesController(ISender sender) : ControllerBase
{
    public sealed record StartInvestigationRequest(Guid InvestigatorId);

    public sealed record ScheduleHearingRequest(DateOnly HearingDate, string? HearingNotes);

    public sealed record RecordDecisionRequest(string DecisionSummary, DateOnly DecisionDate);

    public sealed record CloseRequest(string? ClosureNotes);

    public sealed record ActionRequest(
        DisciplinaryActionType ActionType, string Description, DateOnly? SuspensionStartDate, DateOnly? SuspensionEndDate);

    public sealed record RejectActionRequest(string Reason);

    public sealed record AppealActionRequest(string Reason);

    public sealed record ResolveAppealRequest(DisciplinaryAppealOutcome Outcome, string? Notes);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] DisciplinaryCaseStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListDisciplinaryCasesQuery(employeeId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDisciplinaryCaseByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateDisciplinaryCaseCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/start-investigation")]
    public async Task<IActionResult> StartInvestigation(Guid id, [FromBody] StartInvestigationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartDisciplinaryInvestigationCommand(id, request.InvestigatorId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/schedule-hearing")]
    public async Task<IActionResult> ScheduleHearing(Guid id, [FromBody] ScheduleHearingRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ScheduleDisciplinaryHearingCommand(id, request.HearingDate, request.HearingNotes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/record-decision")]
    public async Task<IActionResult> RecordDecision(Guid id, [FromBody] RecordDecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordDisciplinaryDecisionCommand(id, request.DecisionSummary, request.DecisionDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, [FromBody] CloseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseDisciplinaryCaseCommand(id, request.ClosureNotes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/actions")]
    public async Task<IActionResult> ListActions(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListDisciplinaryActionsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/actions")]
    public async Task<IActionResult> AddAction(Guid id, [FromBody] ActionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddDisciplinaryActionCommand(id, request.ActionType, request.Description, request.SuspensionStartDate, request.SuspensionEndDate),
            cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// HR sign-off. Takes no body (HIS-179): the approver is the authenticated caller, and the
    /// <c>ApproveActionRequest(string ApprovedBy)</c> this route used to accept let the caller name somebody
    /// else as the approver of a disciplinary action.
    /// </summary>
    [HttpPut("actions/{actionId:guid}/approve")]
    public async Task<IActionResult> ApproveAction(Guid actionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveDisciplinaryActionByHrCommand(actionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("actions/{actionId:guid}/reject")]
    public async Task<IActionResult> RejectAction(Guid actionId, [FromBody] RejectActionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectDisciplinaryActionByHrCommand(actionId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("actions/{actionId:guid}/issue")]
    public async Task<IActionResult> IssueAction(Guid actionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new IssueDisciplinaryActionCommand(actionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("actions/{actionId:guid}/appeal")]
    public async Task<IActionResult> AppealAction(Guid actionId, [FromBody] AppealActionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FileDisciplinaryActionAppealCommand(actionId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("actions/{actionId:guid}/resolve-appeal")]
    public async Task<IActionResult> ResolveAppeal(Guid actionId, [FromBody] ResolveAppealRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveDisciplinaryActionAppealCommand(actionId, request.Outcome, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records the employee's acknowledgement. Takes no body (HIS-189): who signed is the employee the
    /// case is about, and who recorded it is the authenticated caller -- neither is the caller's to name.
    /// </summary>
    [HttpPut("actions/{actionId:guid}/acknowledge")]
    public async Task<IActionResult> AcknowledgeAction(Guid actionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeDisciplinaryActionCommand(actionId), cancellationToken);
        return result.ToActionResult(this);
    }
}
