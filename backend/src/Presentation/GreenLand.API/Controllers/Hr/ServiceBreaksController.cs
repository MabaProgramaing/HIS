using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.ServiceBreaks.Commands.CloseServiceBreak;
using GreenLand.Application.Features.Hr.ServiceBreaks.Commands.CreateServiceBreak;
using GreenLand.Application.Features.Hr.ServiceBreaks.Queries.ListServiceBreaks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/service-breaks")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ServiceBreaksController(ISender sender) : ControllerBase
{
    public sealed record CloseRequest(DateOnly BreakEnd);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListServiceBreaksQuery(employeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateServiceBreakCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, [FromBody] CloseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseServiceBreakCommand(id, request.BreakEnd), cancellationToken);
        return result.ToActionResult(this);
    }
}
