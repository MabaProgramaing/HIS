using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.ExposureIncidents.Commands.AddExposureFollowUpTest;
using GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ApplyExposureWorkRestriction;
using GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ClearExposureForDuty;
using GreenLand.Application.Features.Hr.ExposureIncidents.Commands.CloseExposureIncident;
using GreenLand.Application.Features.Hr.ExposureIncidents.Commands.LiftExposureWorkRestriction;
using GreenLand.Application.Features.Hr.ExposureIncidents.Commands.RecordExposureAssessment;
using GreenLand.Application.Features.Hr.ExposureIncidents.Commands.RecordExposureFollowUpTestResult;
using GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ReportExposureIncident;
using GreenLand.Application.Features.Hr.ExposureIncidents.Queries.GetExposureIncidentById;
using GreenLand.Application.Features.Hr.ExposureIncidents.Queries.ListExposureFollowUpTests;
using GreenLand.Application.Features.Hr.ExposureIncidents.Queries.ListExposureIncidents;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/exposure-incidents")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ExposureIncidentsController(ISender sender) : ControllerBase
{
    public sealed record AssessRequest(string? AssessmentNotes, bool ProphylaxisGiven, string? ProphylaxisDetails);

    public sealed record WorkRestrictionRequest(string Details, DateOnly StartDate, DateOnly? EndDate);

    public sealed record ClearRequest(string ClearedBy);

    public sealed record CloseRequest(string? ClosureNotes);

    public sealed record FollowUpTestRequest(string TestType, DateOnly TestDate, string? Notes);

    public sealed record FollowUpTestResultRequest(string Result);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] ExposureIncidentStatus? status, [FromQuery] ExposureType? exposureType,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListExposureIncidentsQuery(employeeId, status, exposureType, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetExposureIncidentByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Report(ReportExposureIncidentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/assess")]
    public async Task<IActionResult> Assess(Guid id, [FromBody] AssessRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordExposureAssessmentCommand(id, request.AssessmentNotes, request.ProphylaxisGiven, request.ProphylaxisDetails), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/work-restriction")]
    public async Task<IActionResult> ApplyWorkRestriction(Guid id, [FromBody] WorkRestrictionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApplyExposureWorkRestrictionCommand(id, request.Details, request.StartDate, request.EndDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/work-restriction/lift")]
    public async Task<IActionResult> LiftWorkRestriction(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LiftExposureWorkRestrictionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/clear")]
    public async Task<IActionResult> Clear(Guid id, [FromBody] ClearRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ClearExposureForDutyCommand(id, request.ClearedBy), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, [FromBody] CloseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseExposureIncidentCommand(id, request.ClosureNotes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/follow-up-tests")]
    public async Task<IActionResult> ListFollowUpTests(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListExposureFollowUpTestsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/follow-up-tests")]
    public async Task<IActionResult> AddFollowUpTest(Guid id, [FromBody] FollowUpTestRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AddExposureFollowUpTestCommand(id, request.TestType, request.TestDate, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("follow-up-tests/{testId:guid}/result")]
    public async Task<IActionResult> RecordFollowUpTestResult(Guid testId, [FromBody] FollowUpTestResultRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordExposureFollowUpTestResultCommand(testId, request.Result), cancellationToken);
        return result.ToActionResult(this);
    }
}
