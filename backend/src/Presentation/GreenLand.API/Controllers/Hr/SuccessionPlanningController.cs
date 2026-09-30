using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.ActivateSuccessionPlan;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.AddSuccessionCandidate;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.CreateSuccessionPlan;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.DeactivateSuccessionPlan;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateCurrentHolder;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateRisk;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateSuccessionCandidateAssessment;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.GetSuccessionPlanById;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.ListSuccessionCandidates;
using GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.ListSuccessionPlans;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/succession-plans")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class SuccessionPlanningController(ISender sender) : ControllerBase
{
    public sealed record UpdateCurrentHolderRequest(Guid? CurrentHolderEmployeeId);

    public sealed record UpdateRiskRequest(RiskLevel RiskOfVacancy, string? Notes);

    public sealed record AddCandidateRequest(
        Guid EmployeeId, SuccessionReadinessLevel ReadinessLevel, PotentialRating PotentialRating, RiskLevel RetentionRisk, string? DevelopmentNeeds);

    public sealed record UpdateCandidateAssessmentRequest(
        SuccessionReadinessLevel ReadinessLevel, PotentialRating PotentialRating, RiskLevel RetentionRisk, string? DevelopmentNeeds);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? positionId, [FromQuery] RiskLevel? riskOfVacancy, [FromQuery] bool? isActive,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListSuccessionPlansQuery(positionId, riskOfVacancy, isActive, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("candidates")]
    public async Task<IActionResult> ListCandidates(
        [FromQuery] Guid? planId, [FromQuery] Guid? employeeId, [FromQuery] SuccessionReadinessLevel? readinessLevel,
        [FromQuery] PotentialRating? potentialRating, [FromQuery] RiskLevel? retentionRisk,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var query = new ListSuccessionCandidatesQuery(planId, employeeId, readinessLevel, potentialRating, retentionRisk, pageNumber, pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSuccessionPlanByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateSuccessionPlanCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/current-holder")]
    public async Task<IActionResult> UpdateCurrentHolder(Guid id, [FromBody] UpdateCurrentHolderRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateCurrentHolderCommand(id, request.CurrentHolderEmployeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/risk")]
    public async Task<IActionResult> UpdateRisk(Guid id, [FromBody] UpdateRiskRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateRiskCommand(id, request.RiskOfVacancy, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ActivateSuccessionPlanCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateSuccessionPlanCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/candidates")]
    public async Task<IActionResult> AddCandidate(Guid id, [FromBody] AddCandidateRequest request, CancellationToken cancellationToken)
    {
        var command = new AddSuccessionCandidateCommand(
            id, request.EmployeeId, request.ReadinessLevel, request.PotentialRating, request.RetentionRisk, request.DevelopmentNeeds);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("candidates/{candidateId:guid}")]
    public async Task<IActionResult> UpdateCandidateAssessment(
        Guid candidateId, [FromBody] UpdateCandidateAssessmentRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateSuccessionCandidateAssessmentCommand(
            candidateId, request.ReadinessLevel, request.PotentialRating, request.RetentionRisk, request.DevelopmentNeeds);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
