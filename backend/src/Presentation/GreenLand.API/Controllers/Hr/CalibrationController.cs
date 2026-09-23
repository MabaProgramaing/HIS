using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Calibration.Commands.CloseCalibrationSession;
using GreenLand.Application.Features.Hr.Calibration.Commands.CreateCalibrationSession;
using GreenLand.Application.Features.Hr.Calibration.Commands.RecordCalibrationAdjustment;
using GreenLand.Application.Features.Hr.Calibration.Queries.GetCalibrationSessionById;
using GreenLand.Application.Features.Hr.Calibration.Queries.ListCalibrationAdjustments;
using GreenLand.Application.Features.Hr.Calibration.Queries.ListCalibrationSessions;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/calibration-sessions")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class CalibrationController(ISender sender) : ControllerBase
{
    public sealed record AdjustmentRequest(Guid PerformanceReviewId, decimal AdjustedScore, string Reason, Guid AdjustedById);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? cycleId, [FromQuery] CalibrationSessionStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListCalibrationSessionsQuery(cycleId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCalibrationSessionByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateCalibrationSessionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseCalibrationSessionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/adjustments")]
    public async Task<IActionResult> ListAdjustmentsForSession(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCalibrationAdjustmentsQuery(id, null), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/adjustments")]
    public async Task<IActionResult> RecordAdjustment(Guid id, [FromBody] AdjustmentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordCalibrationAdjustmentCommand(id, request.PerformanceReviewId, request.AdjustedScore, request.Reason, request.AdjustedById),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("adjustments")]
    public async Task<IActionResult> ListAdjustmentsForReview([FromQuery] Guid performanceReviewId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCalibrationAdjustmentsQuery(null, performanceReviewId), cancellationToken);
        return result.ToActionResult(this);
    }
}
