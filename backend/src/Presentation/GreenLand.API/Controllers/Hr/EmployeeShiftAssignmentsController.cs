using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Commands.AssignEmployeeShift;
using GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Queries.ListEmployeeShiftAssignments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/employee-shift-assignments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EmployeeShiftAssignmentsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListEmployeeShiftAssignmentsQuery(employeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Assign(AssignEmployeeShiftCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
