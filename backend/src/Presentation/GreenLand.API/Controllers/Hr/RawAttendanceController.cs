using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.RawAttendance.Commands.IngestDevicePunches;
using GreenLand.Application.Features.Hr.RawAttendance.Commands.RecordManualPunch;
using GreenLand.Application.Features.Hr.RawAttendance.Queries.GetAttendanceRecalculationBacklog;
using GreenLand.Application.Features.Hr.RawAttendance.Queries.ListRawAttendanceTransactions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/raw-attendance")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class RawAttendanceController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? deviceId,
        [FromQuery] DateOnly dateFrom,
        [FromQuery] DateOnly dateTo,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRawAttendanceTransactionsQuery(employeeId, deviceId, dateFrom, dateTo), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("recalculation-backlog")]
    public async Task<IActionResult> GetRecalculationBacklog(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAttendanceRecalculationBacklogQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("devices/{deviceId:guid}/punches")]
    [Idempotent]
    public async Task<IActionResult> IngestDevicePunches(Guid deviceId, [FromBody] IngestDevicePunchesRequest request, CancellationToken cancellationToken)
    {
        var command = new IngestDevicePunchesCommand(deviceId, request.ImportBatchId, request.Punches);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("manual")]
    [Idempotent]
    public async Task<IActionResult> RecordManualPunch(RecordManualPunchCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record IngestDevicePunchesRequest(Guid? ImportBatchId, List<IngestPunchItem> Punches);
}
