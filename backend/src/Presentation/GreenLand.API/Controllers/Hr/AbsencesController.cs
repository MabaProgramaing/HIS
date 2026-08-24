using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Absences.Commands.EscalateAbsence;
using GreenLand.Application.Features.Hr.Absences.Commands.ReclassifyAbsence;
using GreenLand.Application.Features.Hr.Absences.Commands.ReconcileAbsences;
using GreenLand.Application.Features.Hr.Absences.Queries.ListAbsenceRecords;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/absences")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AbsencesController(ISender sender) : ControllerBase
{
    public sealed record ReclassifyRequest(AbsenceType AbsenceType, Guid? LeaveRequestId, string? Notes);

    public sealed record EscalateRequest(Guid EscalatedBy, string? Notes);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] AbsenceType? absenceType,
        [FromQuery] DateOnly? dateFrom, [FromQuery] DateOnly? dateTo, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAbsenceRecordsQuery(employeeId, absenceType, dateFrom, dateTo), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("reconcile")]
    [Idempotent]
    public async Task<IActionResult> Reconcile(ReconcileAbsencesCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reclassify")]
    public async Task<IActionResult> Reclassify(Guid id, [FromBody] ReclassifyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReclassifyAbsenceCommand(id, request.AbsenceType, request.LeaveRequestId, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/escalate")]
    public async Task<IActionResult> Escalate(Guid id, [FromBody] EscalateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EscalateAbsenceCommand(id, request.EscalatedBy, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }
}
