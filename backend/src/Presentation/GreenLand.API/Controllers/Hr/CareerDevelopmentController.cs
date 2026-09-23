using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.CareerDevelopment.Commands.AddDevelopmentActivity;
using GreenLand.Application.Features.Hr.CareerDevelopment.Commands.CancelPlan;
using GreenLand.Application.Features.Hr.CareerDevelopment.Commands.CompleteDevelopmentActivity;
using GreenLand.Application.Features.Hr.CareerDevelopment.Commands.CreatePlan;
using GreenLand.Application.Features.Hr.CareerDevelopment.Commands.MarkPlanAchieved;
using GreenLand.Application.Features.Hr.CareerDevelopment.Commands.StartDevelopmentActivity;
using GreenLand.Application.Features.Hr.CareerDevelopment.Commands.UpdatePlan;
using GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GenerateGapRecommendations;
using GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GetCareerDevelopmentGapAnalysis;
using GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GetPlanById;
using GreenLand.Application.Features.Hr.CareerDevelopment.Queries.ListDevelopmentActivities;
using GreenLand.Application.Features.Hr.CareerDevelopment.Queries.ListPlans;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/career-development-plans")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class CareerDevelopmentController(ISender sender) : ControllerBase
{
    public sealed record UpdatePlanRequest(string CareerGoal, Guid? TargetPositionId, string? Notes);

    public sealed record AddActivityRequest(string Description, DateOnly TargetDate, Guid? TrainingCourseId);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] CareerDevelopmentPlanStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListPlansQuery(employeeId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("gap-analysis")]
    public async Task<IActionResult> GapAnalysis(
        [FromQuery] Guid employeeId, [FromQuery] Guid targetPositionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCareerDevelopmentGapAnalysisQuery(employeeId, targetPositionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("gap-analysis/recommendations")]
    public async Task<IActionResult> GapRecommendations(
        [FromQuery] Guid employeeId, [FromQuery] Guid targetPositionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GenerateGapRecommendationsQuery(employeeId, targetPositionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPlanByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/activities")]
    public async Task<IActionResult> ListActivities(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListDevelopmentActivitiesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreatePlanCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePlanRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdatePlanCommand(id, request.CareerGoal, request.TargetPositionId, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/achieve")]
    public async Task<IActionResult> MarkAchieved(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkPlanAchievedCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelPlanCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/activities")]
    public async Task<IActionResult> AddActivity(Guid id, [FromBody] AddActivityRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddDevelopmentActivityCommand(id, request.Description, request.TargetDate, request.TrainingCourseId), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("activities/{activityId:guid}/start")]
    public async Task<IActionResult> StartActivity(Guid activityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartDevelopmentActivityCommand(activityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("activities/{activityId:guid}/complete")]
    public async Task<IActionResult> CompleteActivity(Guid activityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteDevelopmentActivityCommand(activityId), cancellationToken);
        return result.ToActionResult(this);
    }
}
