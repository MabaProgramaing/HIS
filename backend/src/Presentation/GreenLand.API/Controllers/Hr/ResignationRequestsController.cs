using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.ResignationRequests.Commands.AcknowledgeResignationRequest;
using GreenLand.Application.Features.Hr.ResignationRequests.Commands.ProcessResignationRequest;
using GreenLand.Application.Features.Hr.ResignationRequests.Commands.RejectResignationRequest;
using GreenLand.Application.Features.Hr.ResignationRequests.Queries.ListResignationRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/resignation-requests")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ResignationRequestsController(ISender sender) : ControllerBase
{
    public sealed record DecisionRequest(string? Comments);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? employeeId, [FromQuery] ResignationRequestStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListResignationRequestsQuery(employeeId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeResignationRequestCommand(id, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectResignationRequestCommand(id, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/process")]
    public async Task<IActionResult> Process(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ProcessResignationRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
