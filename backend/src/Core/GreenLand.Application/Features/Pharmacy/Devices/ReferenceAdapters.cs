using System.Collections.Concurrent;
using System.Text;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Devices;

/// <summary>
/// Drops the payload in a watched directory (spec §43).
///
/// <para>
/// The oldest device integration there is and still the commonest: a printer or a carousel watches a
/// folder and takes what appears. The file is named by correlation key, so a redelivery overwrites
/// its own file rather than producing a second job — and the adapter says it was accepted, never that
/// it was done, because a file on disk is not a printed label.
/// </para>
/// </summary>
public sealed class FileDropPharmacyDeviceAdapter(ILogger<FileDropPharmacyDeviceAdapter> logger) : IPharmacyDeviceAdapter
{
    public PharmacyDeviceTransport Transport => PharmacyDeviceTransport.FileDrop;

    public async Task<DeviceDispatchResult> SendAsync(PharmacyDeviceDispatch dispatch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(dispatch.Endpoint))
            return DeviceDispatchResult.Rejected("This device has no drop directory configured.");

        try
        {
            Directory.CreateDirectory(dispatch.Endpoint);

            // The key is the file name, so the same command written twice is the same file. A device
            // that has already taken it will simply not see the second one.
            var fileName = $"{Sanitise(dispatch.CommandType)}-{Sanitise(dispatch.CorrelationKey)}.txt";
            var path = Path.Combine(dispatch.Endpoint, fileName);

            await File.WriteAllTextAsync(path, dispatch.Payload, Encoding.UTF8, cancellationToken);

            return DeviceDispatchResult.Ok(fileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            logger.LogWarning(ex, "Could not write a command for device {DeviceCode} to {Endpoint}.", dispatch.DeviceCode, dispatch.Endpoint);

            return DeviceDispatchResult.Rejected(ex.Message);
        }
    }

    /// <summary>A correlation key is caller-supplied text; it does not get to choose a path.</summary>
    private static string Sanitise(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(value.Length);

        foreach (var character in value)
            builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);

        return builder.ToString();
    }
}

/// <summary>
/// An in-process stand-in for a device that is not there (spec §43).
///
/// <para>
/// For tests, and for a site that has bought the machine but not installed it. It keeps what it was
/// sent so a test can assert on it, and it deliberately does <b>not</b> acknowledge: the
/// acknowledgement is the device's own act, and a simulator that answered for it would hide exactly
/// the failure this contract exists to expose.
/// </para>
/// </summary>
public sealed class SimulatorPharmacyDeviceAdapter : IPharmacyDeviceAdapter
{
    private readonly ConcurrentQueue<PharmacyDeviceDispatch> _sent = new();

    public PharmacyDeviceTransport Transport => PharmacyDeviceTransport.Simulator;

    /// <summary>Everything this simulator has been handed, oldest first.</summary>
    public IReadOnlyList<PharmacyDeviceDispatch> Sent => _sent.ToList();

    /// <summary>Set to make the simulated device refuse, so a caller can be tested against a bad day.</summary>
    public string? RejectWith { get; set; }

    public Task<DeviceDispatchResult> SendAsync(PharmacyDeviceDispatch dispatch, CancellationToken cancellationToken)
    {
        if (RejectWith is { } reason)
            return Task.FromResult(DeviceDispatchResult.Rejected(reason));

        _sent.Enqueue(dispatch);

        return Task.FromResult(DeviceDispatchResult.Ok($"SIM-{dispatch.CorrelationKey}"));
    }
}
