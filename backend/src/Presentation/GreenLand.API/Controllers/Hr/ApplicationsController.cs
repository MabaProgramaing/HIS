using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Applications.Commands.CreateApplication;
using GreenLand.Application.Features.Hr.Applications.Commands.HireCandidate;
using GreenLand.Application.Features.Hr.Applications.Commands.MoveApplicationStage;
using GreenLand.Application.Features.Hr.Applications.Commands.RejectApplication;
using GreenLand.Application.Features.Hr.Applications.Queries.GenerateCandidateMatch;
using GreenLand.Application.Features.Hr.Applications.Queries.GetApplicationById;
using GreenLand.Application.Features.Hr.Applications.Queries.GetApplicationComparison;
using GreenLand.Application.Features.Hr.Applications.Queries.GetRecruitmentAnalytics;
using GreenLand.Application.Features.Hr.Applications.Queries.ListApplications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/applications")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ApplicationsController(ISender sender) : ControllerBase
{
    public sealed record MoveStageRequest(ApplicationStage Stage, string? Notes);

    public sealed record RejectRequest(string? Reason);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? requisitionId,
        [FromQuery] Guid? candidateId,
        [FromQuery] ApplicationStage? stage,
        [FromQuery] bool? isActive,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListApplicationsQuery(requisitionId, candidateId, stage, isActive, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetApplicationByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/candidate-match")]
    public async Task<IActionResult> GenerateCandidateMatch(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GenerateCandidateMatchQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("comparison")]
    public async Task<IActionResult> Comparison([FromQuery] Guid requisitionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetApplicationComparisonQuery(requisitionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("analytics")]
    public async Task<IActionResult> Analytics(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRecruitmentAnalyticsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateApplicationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/stage")]
    public async Task<IActionResult> MoveStage(Guid id, [FromBody] MoveStageRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MoveApplicationStageCommand(id, request.Stage, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectApplicationCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/hire")]
    [Idempotent]
    public async Task<IActionResult> Hire(Guid id, [FromBody] HireCandidateCommand command, CancellationToken cancellationToken)
    {
        if (id != command.ApplicationId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
