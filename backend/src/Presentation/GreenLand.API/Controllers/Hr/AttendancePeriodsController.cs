using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.AttendancePeriods.Commands.CloseAttendancePeriod;
using GreenLand.Application.Features.Hr.AttendancePeriods.Commands.CreateAttendancePeriod;
using GreenLand.Application.Features.Hr.AttendancePeriods.Commands.MarkAttendancePeriodExported;
using GreenLand.Application.Features.Hr.AttendancePeriods.Commands.SubmitAttendancePeriodForReview;
using GreenLand.Application.Features.Hr.AttendancePeriods.Queries.GetAttendancePeriodById;
using GreenLand.Application.Features.Hr.AttendancePeriods.Queries.GetAttendancePeriodExceptions;
using GreenLand.Application.Features.Hr.AttendancePeriods.Queries.ListAttendancePeriods;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/attendance-periods")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AttendancePeriodsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? facilityId, [FromQuery] AttendancePeriodStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAttendancePeriodsQuery(facilityId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAttendancePeriodByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateAttendancePeriodCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit-for-review")]
    public async Task<IActionResult> SubmitForReview(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitAttendancePeriodForReviewCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseAttendancePeriodCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/mark-exported")]
    public async Task<IActionResult> MarkExported(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkAttendancePeriodExportedCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/exceptions")]
    public async Task<IActionResult> ListExceptions(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAttendancePeriodExceptionsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
