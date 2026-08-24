using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.PayrollComponents.Commands.CreatePayrollComponent;
using GreenLand.Application.Features.Hr.PayrollComponents.Commands.SetPayrollComponentActive;
using GreenLand.Application.Features.Hr.PayrollComponents.Commands.UpdatePayrollComponent;
using GreenLand.Application.Features.Hr.PayrollComponents.Queries.ListPayrollComponents;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/payroll-components")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PayrollComponentsController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] PayrollComponentType? componentType, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayrollComponentsQuery(componentType, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreatePayrollComponentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePayrollComponentCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPayrollComponentActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
