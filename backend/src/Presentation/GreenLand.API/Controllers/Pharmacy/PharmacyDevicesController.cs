using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Devices;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Pharmacy devices (spec §43; HIS-115): the registry of label printers, dispensing cabinets and
/// carousels, the commands sent to them, the acknowledgement that a command was carried out, and the
/// reconciliation that refuses to let an unacknowledged command count as done.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/devices")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyDevicesController(ISender sender) : ControllerBase
{
    /// <summary>The registered devices, with how many commands are in flight and how many need a look.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] bool includeInactive = false,
        [FromQuery] PharmacyDeviceKind? kind = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new PharmacyDevicesQuery(includeInactive, kind), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Registers a device, or re-points an existing one.</summary>
    [HttpPost]
    public async Task<IActionResult> Register(RegisterPharmacyDeviceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(
        Guid id, [FromBody] DeviceActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPharmacyDeviceActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Sends a command. The same correlation key twice returns the first command rather than making a
    /// second one — a retrying caller must not print two labels.
    /// </summary>
    [HttpPost("{id:guid}/commands")]
    public async Task<IActionResult> Send(
        Guid id, [FromBody] SendCommandRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SendPharmacyDeviceCommandCommand(id, request.CommandType, request.Payload, request.CorrelationKey),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// The device, or its middleware, says the command was carried out. This is the only thing that
    /// makes a command done.
    /// </summary>
    [HttpPost("{id:guid}/commands/acknowledge")]
    public async Task<IActionResult> Acknowledge(
        Guid id, [FromBody] AcknowledgeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AcknowledgePharmacyDeviceCommandCommand(id, request.CorrelationKey, request.DeviceReference),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>What has been sent, and what became of it.</summary>
    [HttpGet("commands")]
    public async Task<IActionResult> Commands(
        [FromQuery] Guid? deviceId = null,
        [FromQuery] bool needingAttentionOnly = false,
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new PharmacyDeviceCommandsQuery(deviceId, needingAttentionOnly, limit), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// Times out every dispatched command whose device window has closed without an acknowledgement.
    /// Returns how many moved. Meant to be run on a schedule.
    /// </summary>
    [HttpPost("commands/reconcile")]
    public async Task<IActionResult> Reconcile(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReconcilePharmacyDeviceCommandsCommand(), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record DeviceActiveRequest(bool IsActive);

    public sealed record SendCommandRequest(string CommandType, string Payload, string CorrelationKey);

    public sealed record AcknowledgeRequest(string CorrelationKey, string? DeviceReference = null);
}
