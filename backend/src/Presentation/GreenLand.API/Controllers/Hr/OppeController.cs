using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Oppe.Commands.CompleteOppeEvaluation;
using GreenLand.Application.Features.Hr.Oppe.Commands.CreateOppeEvaluation;
using GreenLand.Application.Features.Hr.Oppe.Commands.UpdateOppeMetrics;
using GreenLand.Application.Features.Hr.Oppe.Queries.GetOppeEvaluationById;
using GreenLand.Application.Features.Hr.Oppe.Queries.ListOppeEvaluations;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/oppe")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OppeController(ISender sender) : ControllerBase
{
    public sealed record CompleteRequest(Guid ReviewerId, OppeResult OverallResult);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? employeeId, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListOppeEvaluationsQuery(employeeId, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOppeEvaluationByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateOppeEvaluationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/metrics")]
    public async Task<IActionResult> UpdateMetrics(Guid id, [FromBody] UpdateOppeMetricsCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] CompleteRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteOppeEvaluationCommand(id, request.ReviewerId, request.OverallResult), cancellationToken);
        return result.ToActionResult(this);
    }
}
