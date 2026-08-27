using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetJobCredentialRequirements;
using GreenLand.Application.Features.Hr.Jobs.Commands.CreateJob;
using GreenLand.Application.Features.Hr.Jobs.Commands.SetJobActive;
using GreenLand.Application.Features.Hr.Jobs.Commands.UpdateJob;
using GreenLand.Application.Features.Hr.Jobs.Queries.GetJobById;
using GreenLand.Application.Features.Hr.Jobs.Queries.ListJobs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/jobs")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class JobsController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? jobFamilyId,
        [FromQuery] string? search,
        [FromQuery] bool includeInactive,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListJobsQuery(jobFamilyId, search, includeInactive, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetJobByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateJobCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateJobCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetJobActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Real consumer #2 of the Business Rule Engine (spec §101) -- see
    /// <c>GetJobCredentialRequirementsQueryHandler</c>.</summary>
    [HttpGet("{id:guid}/credential-requirements")]
    public async Task<IActionResult> GetCredentialRequirements(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetJobCredentialRequirementsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
