using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.JobFamilies.Commands.CreateJobFamily;
using GreenLand.Application.Features.Hr.JobFamilies.Commands.SetJobFamilyActive;
using GreenLand.Application.Features.Hr.JobFamilies.Queries.ListJobFamilies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/job-families")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class JobFamiliesController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListJobFamiliesQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateJobFamilyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetJobFamilyActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
