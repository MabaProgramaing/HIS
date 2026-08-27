using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.StaffingStandards.Commands.CreateStaffingStandard;
using GreenLand.Application.Features.Hr.StaffingStandards.Commands.SetStaffingStandardActive;
using GreenLand.Application.Features.Hr.StaffingStandards.Commands.UpdateStaffingStandard;
using GreenLand.Application.Features.Hr.StaffingStandards.Queries.GetStaffingStandardById;
using GreenLand.Application.Features.Hr.StaffingStandards.Queries.ListStaffingStandards;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Workload-Based Staffing standards (spec §87) -- e.g. "1 Registered Nurse per 4 patients."</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/staffing-standards")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class StaffingStandardsController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? orgUnitId,
        [FromQuery] Guid? jobId,
        [FromQuery] WorkloadMetricType? metricType,
        [FromQuery] bool includeInactive,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListStaffingStandardsQuery(
            orgUnitId, jobId, metricType, includeInactive, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetStaffingStandardByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateStaffingStandardCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateStaffingStandardCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetStaffingStandardActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
