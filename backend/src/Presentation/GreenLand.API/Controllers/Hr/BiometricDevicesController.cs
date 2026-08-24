using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.BiometricDevices.Commands.CreateBiometricDevice;
using GreenLand.Application.Features.Hr.BiometricDevices.Commands.SetBiometricDeviceActive;
using GreenLand.Application.Features.Hr.BiometricDevices.Commands.UpdateBiometricDevice;
using GreenLand.Application.Features.Hr.BiometricDevices.Queries.GetBiometricDeviceById;
using GreenLand.Application.Features.Hr.BiometricDevices.Queries.ListBiometricDevices;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/biometric-devices")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class BiometricDevicesController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? facilityId, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListBiometricDevicesQuery(facilityId, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetBiometricDeviceByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateBiometricDeviceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateBiometricDeviceCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetBiometricDeviceActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
