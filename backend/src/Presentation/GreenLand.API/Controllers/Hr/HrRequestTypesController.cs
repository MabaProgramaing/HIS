using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.HrRequestTypes.Commands.CreateHrRequestType;
using GreenLand.Application.Features.Hr.HrRequestTypes.Commands.SetHrRequestTypeActive;
using GreenLand.Application.Features.Hr.HrRequestTypes.Commands.UpdateHrRequestType;
using GreenLand.Application.Features.Hr.HrRequestTypes.Queries.ListHrRequestTypes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/request-types")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class HrRequestTypesController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListHrRequestTypesQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateHrRequestTypeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateHrRequestTypeCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetHrRequestTypeActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
