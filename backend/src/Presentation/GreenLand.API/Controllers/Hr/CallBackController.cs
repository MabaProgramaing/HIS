using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.CallBack.Commands.ApproveCallBackEvent;
using GreenLand.Application.Features.Hr.CallBack.Commands.CreateCallBackEvent;
using GreenLand.Application.Features.Hr.CallBack.Commands.RecordCallBackAttendance;
using GreenLand.Application.Features.Hr.CallBack.Commands.RejectCallBackEvent;
using GreenLand.Application.Features.Hr.CallBack.Queries.GetCallBackEventById;
using GreenLand.Application.Features.Hr.CallBack.Queries.ListCallBackEvents;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/call-back")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class CallBackController(ISender sender) : ControllerBase
{
    public sealed record RecordAttendanceRequest(DateTimeOffset ArrivalAt, DateTimeOffset DepartureAt, decimal WorkedHours, decimal? Compensation);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? employeeId, [FromQuery] CallBackStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCallBackEventsQuery(employeeId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCallBackEventByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateCallBackEventCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/attendance")]
    public async Task<IActionResult> RecordAttendance(Guid id, [FromBody] RecordAttendanceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordCallBackAttendanceCommand(id, request.ArrivalAt, request.DepartureAt, request.WorkedHours, request.Compensation), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveCallBackEventCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectCallBackEventCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
