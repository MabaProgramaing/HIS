using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.AcknowledgeReview;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.CompleteReviewCalibration;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.CreateReview;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.RecordReviewScores;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SkipSelfAssessment;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.StartReview;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SubmitReview;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Queries.GetReviewById;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Queries.ListReviews;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/performance-reviews")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PerformanceReviewsController(ISender sender) : ControllerBase
{
    public sealed record ScoresRequest(decimal GoalsScore, decimal CompetenciesScore, decimal BehaviorScore, decimal AttendanceScore, string? ManagerComments);

    public sealed record AcknowledgeRequest(string? EmployeeComments);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] Guid? cycleId, [FromQuery] PerformanceReviewStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListReviewsQuery(employeeId, cycleId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetReviewByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateReviewCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/start")]
    public async Task<IActionResult> Start(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartReviewCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/self-assessment/skip")]
    public async Task<IActionResult> SkipSelfAssessment(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SkipSelfAssessmentCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/calibration/complete")]
    public async Task<IActionResult> CompleteCalibration(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteReviewCalibrationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/scores")]
    public async Task<IActionResult> RecordScores(Guid id, [FromBody] ScoresRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordReviewScoresCommand(id, request.GoalsScore, request.CompetenciesScore, request.BehaviorScore, request.AttendanceScore, request.ManagerComments),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitReviewCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, [FromBody] AcknowledgeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeReviewCommand(id, request.EmployeeComments), cancellationToken);
        return result.ToActionResult(this);
    }
}
