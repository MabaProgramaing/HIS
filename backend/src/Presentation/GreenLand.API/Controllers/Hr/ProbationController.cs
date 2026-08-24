using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Probation.Commands.RecordProbationReview;
using GreenLand.Application.Features.Hr.Probation.Commands.StartProbation;
using GreenLand.Application.Features.Hr.Probation.Queries.GetProbationRecordById;
using GreenLand.Application.Features.Hr.Probation.Queries.ListProbationRecords;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/probation")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ProbationController(ISender sender) : ControllerBase
{
    public sealed record StartRequest(Guid EmployeeId, Guid? ContractId, DateOnly StartDate, int PeriodMonths);

    public sealed record RecordReviewRequest(
        ProbationReviewType ReviewType, DateOnly ReviewDate, Guid ReviewerId, int? Rating, string? Notes,
        ProbationOutcome? Outcome, DateOnly? NewEndDate);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId,
        [FromQuery] ProbationStatus? status,
        [FromQuery] bool openOnly,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListProbationRecordsQuery(employeeId, status, openOnly, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetProbationRecordByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("start")]
    [Idempotent]
    public async Task<IActionResult> Start([FromBody] StartRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new StartProbationCommand(request.EmployeeId, request.ContractId, request.StartDate, request.PeriodMonths), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/reviews")]
    [Idempotent]
    public async Task<IActionResult> RecordReview(Guid id, [FromBody] RecordReviewRequest request, CancellationToken cancellationToken)
    {
        var command = new RecordProbationReviewCommand(
            id, request.ReviewType, request.ReviewDate, request.ReviewerId, request.Rating, request.Notes,
            request.Outcome, request.NewEndDate);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
