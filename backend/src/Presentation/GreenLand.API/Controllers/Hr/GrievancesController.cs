using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.GrievanceManagement.Commands.AddGrievanceInvestigationNote;
using GreenLand.Application.Features.Hr.GrievanceManagement.Commands.AssignGrievanceInvestigator;
using GreenLand.Application.Features.Hr.GrievanceManagement.Commands.DismissGrievance;
using GreenLand.Application.Features.Hr.GrievanceManagement.Commands.EscalateGrievance;
using GreenLand.Application.Features.Hr.GrievanceManagement.Commands.FileGrievance;
using GreenLand.Application.Features.Hr.GrievanceManagement.Commands.FileGrievanceAppeal;
using GreenLand.Application.Features.Hr.GrievanceManagement.Commands.ResolveGrievance;
using GreenLand.Application.Features.Hr.GrievanceManagement.Commands.ResolveGrievanceAppeal;
using GreenLand.Application.Features.Hr.GrievanceManagement.Queries.GetGrievanceById;
using GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievanceInvestigationNotes;
using GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievances;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/grievances")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class GrievancesController(ISender sender) : ControllerBase
{
    public sealed record AssignInvestigatorRequest(Guid InvestigatorId, DateOnly? SlaDueDate);

    public sealed record EscalateRequest(string Reason);

    public sealed record ResolveRequest(string Outcome, string? Notes);

    public sealed record DismissRequest(string Reason);

    public sealed record AppealRequest(string Reason);

    public sealed record ResolveAppealRequest(string Outcome);

    public sealed record InvestigationNoteRequest(string Note, string RecordedBy);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] GrievanceStatus? status, [FromQuery] GrievanceCategory? category,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListGrievancesQuery(employeeId, status, category, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetGrievanceByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(FileGrievanceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/assign-investigator")]
    public async Task<IActionResult> AssignInvestigator(Guid id, [FromBody] AssignInvestigatorRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignGrievanceInvestigatorCommand(id, request.InvestigatorId, request.SlaDueDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/escalate")]
    public async Task<IActionResult> Escalate(Guid id, [FromBody] EscalateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EscalateGrievanceCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(Guid id, [FromBody] ResolveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveGrievanceCommand(id, request.Outcome, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/dismiss")]
    public async Task<IActionResult> Dismiss(Guid id, [FromBody] DismissRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DismissGrievanceCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/appeal")]
    public async Task<IActionResult> Appeal(Guid id, [FromBody] AppealRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FileGrievanceAppealCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/appeal/resolve")]
    public async Task<IActionResult> ResolveAppeal(Guid id, [FromBody] ResolveAppealRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveGrievanceAppealCommand(id, request.Outcome), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/investigation-notes")]
    public async Task<IActionResult> ListInvestigationNotes(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListGrievanceInvestigationNotesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/investigation-notes")]
    public async Task<IActionResult> AddInvestigationNote(Guid id, [FromBody] InvestigationNoteRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AddGrievanceInvestigationNoteCommand(id, request.Note, request.RecordedBy), cancellationToken);
        return result.ToActionResult(this);
    }
}
