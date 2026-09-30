using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.OccupationalHealth.Commands.CancelOccupationalHealthAssessment;
using GreenLand.Application.Features.Hr.OccupationalHealth.Commands.CompleteOccupationalHealthAssessment;
using GreenLand.Application.Features.Hr.OccupationalHealth.Commands.ScheduleOccupationalHealthAssessment;
using GreenLand.Application.Features.Hr.OccupationalHealth.Queries.GetDueOccupationalHealthAssessments;
using GreenLand.Application.Features.Hr.OccupationalHealth.Queries.GetOccupationalHealthAssessmentById;
using GreenLand.Application.Features.Hr.OccupationalHealth.Queries.ListOccupationalHealthAssessments;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/occupational-health")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OccupationalHealthController(ISender sender) : ControllerBase
{
    public sealed record ScheduleRequest(Guid EmployeeId, OccupationalAssessmentType AssessmentType, DateOnly ScheduledDate, string? Notes);

    public sealed record CompleteRequest(
        FitnessForWorkStatus FitnessStatus, string ConductedBy, string? RestrictionDetails,
        DateOnly? RestrictionStartDate, DateOnly? RestrictionEndDate, DateOnly? NextAssessmentDueDate);

    public sealed record CancelRequest(string Reason);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId,
        [FromQuery] OccupationalAssessmentType? assessmentType,
        [FromQuery] OccupationalHealthAssessmentStatus? status,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListOccupationalHealthAssessmentsQuery(
            employeeId, assessmentType, status, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("due")]
    public async Task<IActionResult> Due(
        [FromQuery] int daysAhead, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new GetDueOccupationalHealthAssessmentsQuery(daysAhead == 0 ? 90 : daysAhead, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOccupationalHealthAssessmentByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Schedule([FromBody] ScheduleRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ScheduleOccupationalHealthAssessmentCommand(request.EmployeeId, request.AssessmentType, request.ScheduledDate, request.Notes),
            cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] CompleteRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CompleteOccupationalHealthAssessmentCommand(
                id, request.FitnessStatus, request.ConductedBy, request.RestrictionDetails,
                request.RestrictionStartDate, request.RestrictionEndDate, request.NextAssessmentDueDate),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelOccupationalHealthAssessmentCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
