using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>What kind of machine this is (spec §43).</summary>
public enum PharmacyDeviceKind
{
    LabelPrinter = 1,

    /// <summary>An automated dispensing cabinet on a ward.</summary>
    AutomatedDispensingCabinet = 2,

    /// <summary>A storage carousel or robot in the pharmacy.</summary>
    Carousel = 3,
}

/// <summary>
/// How a command physically reaches the device (spec §43).
///
/// <para>
/// <b>This is the transport, never the protocol.</b> The payload a device expects is its vendor's
/// business — ZPL for one printer, a proprietary XML for another — and this system does not guess at
/// it. What it fixes is the shape of the conversation: something is sent, the device says it took it,
/// and until the device says so the command is not done.
/// </para>
/// </summary>
public enum PharmacyDeviceTransport
{
    /// <summary>A file dropped in a watched directory. The oldest integration there is, and still the commonest.</summary>
    FileDrop = 1,

    /// <summary>An HTTP POST to the endpoint the device or its middleware exposes.</summary>
    Http = 2,

    /// <summary>An in-process stand-in. For tests and for a site that has bought the machine but not installed it.</summary>
    Simulator = 3,
}

/// <summary>Where a dispatched command has got to (spec §43).</summary>
public enum PharmacyDeviceCommandStatus
{
    /// <summary>Written down, not yet sent.</summary>
    Pending = 1,

    /// <summary>The adapter handed it over and the device took it. <b>Not done.</b></summary>
    Dispatched = 2,

    /// <summary>The device said it did the thing. This is the only status that counts as done.</summary>
    Acknowledged = 3,

    /// <summary>The adapter could not hand it over, or the device refused it.</summary>
    Failed = 4,

    /// <summary>
    /// Dispatched, and no acknowledgement arrived inside the device's window. Deliberately distinct
    /// from <see cref="Failed"/>: the label may well have printed, and somebody has to go and look.
    /// </summary>
    TimedOut = 5,
}

/// <summary>
/// A registered pharmacy device (spec §43).
///
/// <para>
/// <see cref="VendorName"/> is free text on purpose, exactly as <c>BiometricDevice</c>'s is: the
/// moment a manufacturer becomes an enum member, integrating the next one becomes a code change.
/// What the system fixes is the contract — a transport, an endpoint, and a window inside which an
/// acknowledgement has to arrive.
/// </para>
/// </summary>
public sealed class PharmacyDevice : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public PharmacyDeviceKind Kind { get; private set; }

    public PharmacyDeviceTransport Transport { get; private set; }

    /// <summary>
    /// Where the adapter sends to: a directory for <see cref="PharmacyDeviceTransport.FileDrop"/>, a
    /// URL for <see cref="PharmacyDeviceTransport.Http"/>, ignored for the simulator. Opaque to the
    /// domain, which is the point — a new transport does not change this entity.
    /// </summary>
    public string? Endpoint { get; private set; }

    public Guid? PharmacyLocationId { get; private set; }

    /// <summary>Free text, never an enum. See the class remarks.</summary>
    public string? VendorName { get; private set; }

    /// <summary>
    /// How long a dispatched command may wait for its acknowledgement. Per device because a label
    /// printer answers in seconds and a carousel picking a tote does not.
    /// </summary>
    public int AcknowledgementTimeoutSeconds { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset? LastDispatchAt { get; private set; }

    public DateTimeOffset? LastAcknowledgementAt { get; private set; }

    private PharmacyDevice()
    {
    }

    public static PharmacyDevice Register(
        string code,
        string name,
        PharmacyDeviceKind kind,
        PharmacyDeviceTransport transport,
        string? endpoint = null,
        Guid? pharmacyLocationId = null,
        string? vendorName = null,
        int acknowledgementTimeoutSeconds = 120)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("A device code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A device name is required.", nameof(name));

        if (acknowledgementTimeoutSeconds is < 1 or > 86400)
            throw new ArgumentOutOfRangeException(nameof(acknowledgementTimeoutSeconds), "A device answers within a second and a day.");

        // A transport that needs somewhere to send to, with nowhere to send to, is a device that will
        // fail on its first command instead of at the moment somebody could still fix it.
        if (transport is PharmacyDeviceTransport.FileDrop or PharmacyDeviceTransport.Http
            && string.IsNullOrWhiteSpace(endpoint))
        {
            throw new ArgumentException($"A '{transport}' device needs an endpoint.", nameof(endpoint));
        }

        return new PharmacyDevice
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Kind = kind,
            Transport = transport,
            Endpoint = Trimmed(endpoint),
            PharmacyLocationId = pharmacyLocationId,
            VendorName = Trimmed(vendorName),
            AcknowledgementTimeoutSeconds = acknowledgementTimeoutSeconds,
            IsActive = true,
        };
    }

    public void Update(
        string name,
        string? endpoint,
        Guid? pharmacyLocationId,
        string? vendorName,
        int acknowledgementTimeoutSeconds)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A device name is required.", nameof(name));

        if (acknowledgementTimeoutSeconds is < 1 or > 86400)
            throw new ArgumentOutOfRangeException(nameof(acknowledgementTimeoutSeconds), "A device answers within a second and a day.");

        if (Transport is PharmacyDeviceTransport.FileDrop or PharmacyDeviceTransport.Http
            && string.IsNullOrWhiteSpace(endpoint))
        {
            throw new ArgumentException($"A '{Transport}' device needs an endpoint.", nameof(endpoint));
        }

        Name = name.Trim();
        Endpoint = Trimmed(endpoint);
        PharmacyLocationId = pharmacyLocationId;
        VendorName = Trimmed(vendorName);
        AcknowledgementTimeoutSeconds = acknowledgementTimeoutSeconds;
    }

    public void RecordDispatch(DateTimeOffset at) => LastDispatchAt = at;

    public void RecordAcknowledgement(DateTimeOffset at) => LastAcknowledgementAt = at;

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>
/// One thing asked of one device, and what became of it (spec §43).
///
/// <para>
/// <b>Dispatched is not done.</b> A command the adapter handed over is a command in flight: the
/// printer may be out of labels, the cabinet may have refused the drawer. Only
/// <see cref="PharmacyDeviceCommandStatus.Acknowledged"/> means the device did the thing, and the
/// reconciliation sweep exists precisely to stop "sent" quietly becoming "fine".
/// </para>
/// </summary>
public sealed class PharmacyDeviceCommand : AuditableEntity
{
    public Guid PharmacyDeviceId { get; private set; }

    /// <summary>What was asked — "PrintLabel", "DispenseBin". Free text, because the verbs are the vendor's.</summary>
    public string CommandType { get; private set; } = null!;

    /// <summary>What was sent, verbatim. Opaque here; the adapter and the device agree on its meaning.</summary>
    public string Payload { get; private set; } = null!;

    /// <summary>
    /// The caller's own key for this request, unique per device. Sending the same key twice returns
    /// the first command rather than making a second one — a retrying caller must not print two
    /// labels.
    /// </summary>
    public string CorrelationKey { get; private set; } = null!;

    public PharmacyDeviceCommandStatus Status { get; private set; }

    /// <summary>What the device calls this job, when it says. The handle a person needs to go and look.</summary>
    public string? DeviceReference { get; private set; }

    public Guid? RequestedByUserId { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset? DispatchedAt { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    public int AttemptCount { get; private set; }

    public string? LastError { get; private set; }

    private PharmacyDeviceCommand()
    {
    }

    public static PharmacyDeviceCommand Queue(
        Guid pharmacyDeviceId,
        string commandType,
        string payload,
        string correlationKey,
        DateTimeOffset requestedAt,
        Guid? requestedByUserId = null)
    {
        if (pharmacyDeviceId == Guid.Empty)
            throw new ArgumentException("A device is required.", nameof(pharmacyDeviceId));

        if (string.IsNullOrWhiteSpace(commandType))
            throw new ArgumentException("A command type is required.", nameof(commandType));

        if (string.IsNullOrWhiteSpace(correlationKey))
            throw new ArgumentException("A correlation key is required -- it is what stops a retry printing twice.", nameof(correlationKey));

        return new PharmacyDeviceCommand
        {
            PharmacyDeviceId = pharmacyDeviceId,
            CommandType = commandType.Trim(),
            Payload = payload ?? string.Empty,
            CorrelationKey = correlationKey.Trim(),
            Status = PharmacyDeviceCommandStatus.Pending,
            RequestedAt = requestedAt,
            RequestedByUserId = requestedByUserId,
        };
    }

    /// <summary>The adapter handed it over and the device took it. Still in flight.</summary>
    public void MarkDispatched(DateTimeOffset at, string? deviceReference)
    {
        if (Status is PharmacyDeviceCommandStatus.Acknowledged)
            throw new InvalidOperationException("An acknowledged command cannot be dispatched again.");

        Status = PharmacyDeviceCommandStatus.Dispatched;
        DispatchedAt = at;
        DeviceReference = string.IsNullOrWhiteSpace(deviceReference) ? DeviceReference : deviceReference.Trim();
        AttemptCount++;
        LastError = null;
    }

    public void MarkFailed(DateTimeOffset at, string error)
    {
        if (Status is PharmacyDeviceCommandStatus.Acknowledged)
            throw new InvalidOperationException("An acknowledged command cannot then fail.");

        Status = PharmacyDeviceCommandStatus.Failed;
        AttemptCount++;
        LastError = string.IsNullOrWhiteSpace(error) ? "The device rejected the command." : error.Trim();
        _ = at;
    }

    /// <summary>
    /// The device says it did the thing. Idempotent: a device that acknowledges twice is a device
    /// being careful, not an error, and the first acknowledgement is the one that counts.
    /// </summary>
    public bool Acknowledge(DateTimeOffset at, string? deviceReference)
    {
        if (Status is PharmacyDeviceCommandStatus.Acknowledged)
            return false;

        Status = PharmacyDeviceCommandStatus.Acknowledged;
        AcknowledgedAt = at;
        DeviceReference = string.IsNullOrWhiteSpace(deviceReference) ? DeviceReference : deviceReference.Trim();
        LastError = null;

        return true;
    }

    /// <summary>
    /// The window closed with no answer. Only a dispatched command can time out — a failure already
    /// knows what went wrong, and a pending one was never sent.
    /// </summary>
    public bool TimeOut(int timeoutSeconds, DateTimeOffset asOf)
    {
        if (Status is not PharmacyDeviceCommandStatus.Dispatched)
            return false;

        if (DispatchedAt is not { } dispatched || dispatched.AddSeconds(timeoutSeconds) > asOf)
            return false;

        Status = PharmacyDeviceCommandStatus.TimedOut;
        LastError = $"No acknowledgement within {timeoutSeconds} seconds of dispatch.";

        return true;
    }

    /// <summary>Only an acknowledgement counts as done. Named, because the whole task turns on it.</summary>
    public bool IsComplete => Status is PharmacyDeviceCommandStatus.Acknowledged;

    /// <summary>Whether a person needs to look at this one.</summary>
    public bool NeedsAttention =>
        Status is PharmacyDeviceCommandStatus.Failed or PharmacyDeviceCommandStatus.TimedOut;
}
