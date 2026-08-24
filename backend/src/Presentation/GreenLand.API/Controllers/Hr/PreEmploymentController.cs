using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.PreEmployment.Commands.InitiatePreEmploymentChecks;
using GreenLand.Application.Features.Hr.PreEmployment.Commands.RecordPreEmploymentCheckResult;
using GreenLand.Application.Features.Hr.PreEmployment.Queries.ListPreEmploymentChecks;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/pre-employment-checks")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PreEmploymentController(ISender sender) : ControllerBase
{
    public sealed record ResultRequest(PreEmploymentCheckStatus Status, Guid? VerifiedByEmployeeId, string? Notes);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid applicationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPreEmploymentChecksQuery(applicationId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{applicationId:guid}/initiate")]
    [Idempotent]
    public async Task<IActionResult> Initiate(Guid applicationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new InitiatePreEmploymentChecksCommand(applicationId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/result")]
    public async Task<IActionResult> RecordResult(Guid id, [FromBody] ResultRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordPreEmploymentCheckResultCommand(id, request.Status, request.VerifiedByEmployeeId, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }
}
