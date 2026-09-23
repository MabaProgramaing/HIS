using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Offboarding.Commands.AcknowledgeOffboardingCaseByManager;
using GreenLand.Application.Features.Hr.Offboarding.Commands.AddKnowledgeTransferTask;
using GreenLand.Application.Features.Hr.Offboarding.Commands.CalculateFinalSettlement;
using GreenLand.Application.Features.Hr.Offboarding.Commands.CloseOffboardingCase;
using GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteKnowledgeTransferTask;
using GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingClearance;
using GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingClearanceStage;
using GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingHrReview;
using GreenLand.Application.Features.Hr.Offboarding.Commands.CreateOffboardingCase;
using GreenLand.Application.Features.Hr.Offboarding.Commands.MarkExperienceCertificateIssued;
using GreenLand.Application.Features.Hr.Offboarding.Commands.RecordExitInterview;
using GreenLand.Application.Features.Hr.Offboarding.Commands.RecordKnowledgeTransfer;
using GreenLand.Application.Features.Hr.Offboarding.Commands.StartOffboardingClearance;
using GreenLand.Application.Features.Hr.Offboarding.Commands.WaiveOffboardingClearance;
using GreenLand.Application.Features.Hr.Offboarding.Queries.GetFinalSettlementPreview;
using GreenLand.Application.Features.Hr.Offboarding.Queries.GetOffboardingCaseById;
using GreenLand.Application.Features.Hr.Offboarding.Queries.ListKnowledgeTransferTasks;
using GreenLand.Application.Features.Hr.Offboarding.Queries.ListOffboardingCases;
using GreenLand.Application.Features.Hr.Offboarding.Queries.ListOffboardingClearances;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/offboarding-cases")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OffboardingCasesController(ISender sender) : ControllerBase
{
    public sealed record NotesRequest(string? Notes);

    public sealed record ExitInterviewRequest(
        string? ManagerFeedback, string? WorkEnvironmentFeedback, string? CompensationFeedback, string? CareerFeedback,
        bool? RehireRecommended, string? Notes);

    public sealed record AddKnowledgeTransferTaskRequest(string Description, Guid? SuccessorEmployeeId, DateOnly DueDate);

    public sealed record CompleteClearanceRequest(string CompletedBy, string? Notes, bool AcknowledgeOutstandingBalance);

    public sealed record WaiveClearanceRequest(string WaivedBy, string Reason);

    public sealed record CloseRequest(bool RehireEligible, string? RehireNotes, string? ClosureNotes);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] OffboardingCaseStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListOffboardingCasesQuery(employeeId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOffboardingCaseByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateOffboardingCaseCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeOffboardingCaseByManagerCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/hr-review")]
    public async Task<IActionResult> CompleteHrReview(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteOffboardingHrReviewCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/exit-interview")]
    public async Task<IActionResult> RecordExitInterview(Guid id, [FromBody] ExitInterviewRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordExitInterviewCommand(
                id, request.ManagerFeedback, request.WorkEnvironmentFeedback, request.CompensationFeedback, request.CareerFeedback,
                request.RehireRecommended, request.Notes),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/knowledge-transfer")]
    public async Task<IActionResult> RecordKnowledgeTransfer(Guid id, [FromBody] NotesRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordKnowledgeTransferCommand(id, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/knowledge-transfer-tasks")]
    public async Task<IActionResult> ListKnowledgeTransferTasks(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListKnowledgeTransferTasksQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/knowledge-transfer-tasks")]
    public async Task<IActionResult> AddKnowledgeTransferTask(Guid id, [FromBody] AddKnowledgeTransferTaskRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddKnowledgeTransferTaskCommand(id, request.Description, request.SuccessorEmployeeId, request.DueDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("knowledge-transfer-tasks/{taskId:guid}/complete")]
    public async Task<IActionResult> CompleteKnowledgeTransferTask(Guid taskId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteKnowledgeTransferTaskCommand(taskId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/experience-certificate")]
    public async Task<IActionResult> MarkExperienceCertificateIssued(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkExperienceCertificateIssuedCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/start-clearance")]
    public async Task<IActionResult> StartClearance(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartOffboardingClearanceCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/clearances")]
    public async Task<IActionResult> ListClearances(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListOffboardingClearancesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("clearances/{clearanceId:guid}/complete")]
    public async Task<IActionResult> CompleteClearance(Guid clearanceId, [FromBody] CompleteClearanceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CompleteOffboardingClearanceCommand(clearanceId, request.CompletedBy, request.Notes, request.AcknowledgeOutstandingBalance),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("clearances/{clearanceId:guid}/waive")]
    public async Task<IActionResult> WaiveClearance(Guid clearanceId, [FromBody] WaiveClearanceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new WaiveOffboardingClearanceCommand(clearanceId, request.WaivedBy, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete-clearance-stage")]
    public async Task<IActionResult> CompleteClearanceStage(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteOffboardingClearanceStageCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/final-settlement-preview")]
    public async Task<IActionResult> GetFinalSettlementPreview(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetFinalSettlementPreviewQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/calculate-final-settlement")]
    public async Task<IActionResult> CalculateFinalSettlement(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CalculateFinalSettlementCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, [FromBody] CloseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseOffboardingCaseCommand(id, request.RehireEligible, request.RehireNotes, request.ClosureNotes), cancellationToken);
        return result.ToActionResult(this);
    }
}
