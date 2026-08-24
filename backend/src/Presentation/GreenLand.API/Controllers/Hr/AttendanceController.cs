using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Attendance.Commands.RecalculateAttendance;
using GreenLand.Application.Features.Hr.Attendance.Queries.ListAttendanceRecords;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/attendance")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AttendanceController(ISender sender) : ControllerBase
{
    [HttpGet("records")]
    public async Task<IActionResult> ListRecords(
        [FromQuery] Guid? employeeId,
        [FromQuery] DateOnly dateFrom,
        [FromQuery] DateOnly dateTo,
        [FromQuery] bool exceptionsOnly,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAttendanceRecordsQuery(employeeId, dateFrom, dateTo, exceptionsOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("recalculate")]
    [Idempotent]
    public async Task<IActionResult> Recalculate(RecalculateAttendanceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
