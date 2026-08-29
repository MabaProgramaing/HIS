using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Contracts.Commands.ActivateContract;
using GreenLand.Application.Features.Hr.Contracts.Commands.CreateContract;
using GreenLand.Application.Features.Hr.Contracts.Commands.ExtendContract;
using GreenLand.Application.Features.Hr.Contracts.Commands.ReactivateContract;
using GreenLand.Application.Features.Hr.Contracts.Commands.ReviseContract;
using GreenLand.Application.Features.Hr.Contracts.Commands.SendContractForSignature;
using GreenLand.Application.Features.Hr.Contracts.Commands.SignContractAsEmployee;
using GreenLand.Application.Features.Hr.Contracts.Commands.SignContractAsHr;
using GreenLand.Application.Features.Hr.Contracts.Commands.SuspendContract;
using GreenLand.Application.Features.Hr.Contracts.Commands.TerminateContract;
using GreenLand.Application.Features.Hr.Contracts.Commands.UpdateContract;
using GreenLand.Application.Features.Hr.Contracts.Queries.GetContractById;
using GreenLand.Application.Features.Hr.Contracts.Queries.GetExpiringContracts;
using GreenLand.Application.Features.Hr.Contracts.Queries.ListContracts;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/contracts")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ContractsController(ISender sender) : ControllerBase
{
    public sealed record SignRequest(string SignedBy);

    public sealed record ExtendRequest(DateOnly NewEndDate);

    public sealed record TerminateRequest(DateOnly TerminationDate, string? Reason);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId,
        [FromQuery] ContractStatus? status,
        [FromQuery] ContractType? contractType,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListContractsQuery(employeeId, status, contractType, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("expiring")]
    public async Task<IActionResult> Expiring(
        [FromQuery] int daysAhead, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new GetExpiringContractsQuery(daysAhead == 0 ? 30 : daysAhead, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetContractByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateContractCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/revise")]
    [Idempotent]
    public async Task<IActionResult> Revise(Guid id, [FromBody] ReviseContractCommand command, CancellationToken cancellationToken)
    {
        if (id != command.ContractId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateContractCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/send-for-signature")]
    public async Task<IActionResult> SendForSignature(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SendContractForSignatureCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ActivateContractCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SuspendContractCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReactivateContractCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/extend")]
    public async Task<IActionResult> Extend(Guid id, [FromBody] ExtendRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ExtendContractCommand(id, request.NewEndDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/terminate")]
    public async Task<IActionResult> Terminate(Guid id, [FromBody] TerminateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TerminateContractCommand(id, request.TerminationDate, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/sign/employee")]
    public async Task<IActionResult> SignAsEmployee(Guid id, [FromBody] SignRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SignContractAsEmployeeCommand(id, request.SignedBy), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/sign/hr")]
    public async Task<IActionResult> SignAsHr(Guid id, [FromBody] SignRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SignContractAsHrCommand(id, request.SignedBy), cancellationToken);
        return result.ToActionResult(this);
    }
}
