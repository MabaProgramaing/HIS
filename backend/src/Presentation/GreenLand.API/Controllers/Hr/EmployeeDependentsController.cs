using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Benefits.Commands.CreateEmployeeDependent;
using GreenLand.Application.Features.Hr.Benefits.Commands.SetEmployeeDependentActive;
using GreenLand.Application.Features.Hr.Benefits.Commands.UpdateEmployeeDependent;
using GreenLand.Application.Features.Hr.Benefits.Queries.ListEmployeeDependents;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/employee-dependents")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EmployeeDependentsController(ISender sender) : ControllerBase
{
    public sealed record ActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListEmployeeDependentsQuery(employeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateEmployeeDependentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateEmployeeDependentCommand(id, request.FullName, request.Relationship, request.DateOfBirth, request.NationalId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record UpdateRequest(string FullName, DependentRelationship Relationship, DateOnly? DateOfBirth, string? NationalId);

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] ActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetEmployeeDependentActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
