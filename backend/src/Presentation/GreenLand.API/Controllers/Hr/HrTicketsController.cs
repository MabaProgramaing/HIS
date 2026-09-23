using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.AddTicketComment;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.AssignHrTicket;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.CloseHrTicket;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.CreateHrTicket;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.EscalateHrTicket;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.ResolveHrTicket;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.StartHrTicketProgress;
using GreenLand.Application.Features.Hr.ServiceDesk.Queries.GetHrTicketById;
using GreenLand.Application.Features.Hr.ServiceDesk.Queries.ListHrTickets;
using GreenLand.Application.Features.Hr.ServiceDesk.Queries.ListTicketComments;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Spec §92 HR Service Desk -- the HR-agent-facing side. Employee submission/viewing goes through EssController instead.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/tickets")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class HrTicketsController(ISender sender) : ControllerBase
{
    public sealed record AssignRequest(Guid AgentEmployeeId);

    public sealed record EscalateRequest(string Reason);

    public sealed record ResolveRequest(string ResolutionNotes);

    public sealed record CommentRequest(string Body);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] Guid? assignedAgentEmployeeId, [FromQuery] TicketCategory? category,
        [FromQuery] TicketStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new ListHrTicketsQuery(employeeId, assignedAgentEmployeeId, category, status, pageNumber, pageSize), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetHrTicketByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateHrTicketCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/assign")]
    public async Task<IActionResult> Assign(Guid id, [FromBody] AssignRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignHrTicketCommand(id, request.AgentEmployeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/start-progress")]
    public async Task<IActionResult> StartProgress(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartHrTicketProgressCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/escalate")]
    public async Task<IActionResult> Escalate(Guid id, [FromBody] EscalateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EscalateHrTicketCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(Guid id, [FromBody] ResolveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveHrTicketCommand(id, request.ResolutionNotes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseHrTicketCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/comments")]
    public async Task<IActionResult> ListComments(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListTicketCommentsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<IActionResult> AddComment(Guid id, [FromBody] CommentRequest request, CancellationToken cancellationToken)
    {
        // HR-agent-authored comment: no linked employee record is assumed for the agent here.
        var result = await sender.Send(new AddTicketCommentCommand(id, null, User.Identity?.Name ?? "HR Agent", request.Body), cancellationToken);
        return result.ToActionResult(this);
    }
}
