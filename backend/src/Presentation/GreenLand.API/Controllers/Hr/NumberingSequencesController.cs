using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.NumberingSequences.Commands.CreateNumberingSequence;
using GreenLand.Application.Features.Hr.NumberingSequences.Commands.SetNumberingSequenceActive;
using GreenLand.Application.Features.Hr.NumberingSequences.Queries.ListNumberingSequences;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/numbering-sequences")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class NumberingSequencesController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? facilityId, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListNumberingSequencesQuery(facilityId, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateNumberingSequenceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetNumberingSequenceActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
