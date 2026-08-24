using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Competencies.Commands.CreateCompetency;
using GreenLand.Application.Features.Hr.Competencies.Commands.LinkCompetencyToPosition;
using GreenLand.Application.Features.Hr.Competencies.Commands.RecordCompetencyAssessment;
using GreenLand.Application.Features.Hr.Competencies.Commands.SetCompetencyActive;
using GreenLand.Application.Features.Hr.Competencies.Commands.UnlinkCompetencyFromPosition;
using GreenLand.Application.Features.Hr.Competencies.Queries.GetEmployeeCompetencies;
using GreenLand.Application.Features.Hr.Competencies.Queries.ListCompetencies;
using GreenLand.Application.Features.Hr.Competencies.Queries.ListCompetencyAssessments;
using GreenLand.Application.Features.Hr.Competencies.Queries.ListPositionCompetencies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/competencies")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class CompetenciesController(ISender sender) : ControllerBase
{
    public sealed record ActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCompetenciesQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateCompetencyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] ActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetCompetencyActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("positions/{positionId:guid}")]
    public async Task<IActionResult> ListByPosition(Guid positionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPositionCompetenciesQuery(positionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("positions")]
    [Idempotent]
    public async Task<IActionResult> LinkToPosition(LinkCompetencyToPositionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("positions/{id:guid}")]
    public async Task<IActionResult> UnlinkFromPosition(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UnlinkCompetencyFromPositionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("employees/{employeeId:guid}")]
    public async Task<IActionResult> GetEmployeeCompetencies(Guid employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmployeeCompetenciesQuery(employeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("employees/{employeeId:guid}/assessments")]
    public async Task<IActionResult> ListAssessments(Guid employeeId, [FromQuery] Guid? competencyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCompetencyAssessmentsQuery(employeeId, competencyId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("assessments")]
    [Idempotent]
    public async Task<IActionResult> RecordAssessment(RecordCompetencyAssessmentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
