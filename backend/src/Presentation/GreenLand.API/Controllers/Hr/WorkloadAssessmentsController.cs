using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.WorkloadAssessments.Commands.CreateWorkloadAssessment;
using GreenLand.Application.Features.Hr.WorkloadAssessments.Commands.UpdateWorkloadAssessment;
using GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.GetRequiredStaffingForAssessment;
using GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.GetWorkloadAssessmentById;
using GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.ListWorkloadAssessments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Workload assessments (spec §87) and the live required-staffing computation derived from them.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/workload-assessments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkloadAssessmentsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? orgUnitId,
        [FromQuery] DateOnly? periodStart,
        [FromQuery] DateOnly? periodEnd,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListWorkloadAssessmentsQuery(
            orgUnitId, periodStart, periodEnd, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkloadAssessmentByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/required-staffing")]
    public async Task<IActionResult> GetRequiredStaffing(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRequiredStaffingForAssessmentQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateWorkloadAssessmentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateWorkloadAssessmentCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
