using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Features.Pharmacy.Devices;

/// <summary>
/// One thing to send to one device (spec §43).
///
/// <para>
/// Everything a vendor cares about is in <see cref="Payload"/> and opaque to this system. What the
/// contract fixes is the envelope: which device, what verb, and the caller's own key — which is what
/// lets a retry be recognised as the same request rather than becoming a second label.
/// </para>
/// </summary>
public sealed record PharmacyDeviceDispatch(
    Guid PharmacyDeviceId,
    string DeviceCode,
    PharmacyDeviceKind Kind,
    string? Endpoint,
    string CommandType,
    string Payload,
    string CorrelationKey);

/// <summary>
/// What an adapter managed to do with a dispatch (spec §43).
///
/// <para>
/// <b><see cref="Accepted"/> means the device took it, not that it did it.</b> An adapter that cannot
/// tell the difference should return accepted and let the acknowledgement decide, because the one
/// thing this contract will not do is let "sent" quietly mean "done".
/// </para>
/// </summary>
public sealed record DeviceDispatchResult(bool Accepted, string? DeviceReference = null, string? Error = null)
{
    public static DeviceDispatchResult Ok(string? deviceReference = null) => new(true, deviceReference);

    public static DeviceDispatchResult Rejected(string error) => new(false, null, error);
}

/// <summary>
/// The whole contract a device integration has to satisfy (spec §43).
///
/// <para>
/// This interface is the deliverable. It deliberately says nothing about ZPL, about a vendor's XML,
/// or about how a carousel numbers its totes — guessing any of that would produce an adapter that
/// fits no real machine. It says only: here is a transport you claim to serve, here is something to
/// send, tell me whether the device took it.
/// </para>
///
/// <para>
/// To integrate a device: implement this against your transport, register it in DI, and register the
/// device row with a matching <see cref="PharmacyDeviceTransport"/> and endpoint. Nothing else in the
/// system changes. See <c>docs/backend/Pharmacy/DEVICE-ADAPTERS.md</c>.
/// </para>
/// </summary>
public interface IPharmacyDeviceAdapter
{
    /// <summary>The transport this adapter serves. Exactly one adapter per transport is registered.</summary>
    PharmacyDeviceTransport Transport { get; }

    Task<DeviceDispatchResult> SendAsync(PharmacyDeviceDispatch dispatch, CancellationToken cancellationToken);
}
