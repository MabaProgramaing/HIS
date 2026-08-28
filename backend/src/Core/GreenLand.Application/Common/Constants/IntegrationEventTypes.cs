namespace GreenLand.Application.Common.Constants;

/// <summary>
/// Event-type vocabulary for the Integration Hub's 7 wired-up HR domain events (spec §136-137), now
/// published through the same transactional <c>OutboxMessage</c>/<see cref="Integration.IIntegrationEventPublisher"/>
/// mechanism Inventory uses (<c>InventoryEventTypes</c>) rather than a separate, HR-only log.
/// <c>EmployeePositionChangedDomainEvent</c> (the lower-level "the position field changed" signal
/// <c>Employee.AssignTo</c> raises for both a plain transfer and a promotion) is deliberately NOT
/// published here to avoid a redundant second event alongside <see cref="EmployeeTransferred"/> on
/// every real transfer -- it stays available in the domain for a future non-Hub consumer (e.g. a
/// directory sync) without a subscriber in this pass.
/// </summary>
public static class IntegrationEventTypes
{
    public const string EmployeeCreated = "EmployeeCreated";
    public const string EmployeeActivated = "EmployeeActivated";
    public const string EmployeeTransferred = "EmployeeTransferred";
    public const string EmployeeTerminated = "EmployeeTerminated";
    public const string CredentialExpired = "CredentialExpired";
    public const string PrivilegeSuspended = "PrivilegeSuspended";
    public const string PayrollFinalized = "PayrollFinalized";

    public const int SchemaVersion = 1;

    /// <summary>All 7 HR event types, used by the Integration Hub read model to filter the shared
    /// <c>OutboxMessages</c> table down to HR's own events (that table also carries Inventory's).</summary>
    public static readonly IReadOnlyList<string> All =
    [
        EmployeeCreated, EmployeeActivated, EmployeeTransferred, EmployeeTerminated,
        CredentialExpired, PrivilegeSuspended, PayrollFinalized,
    ];

    /// <summary>Display-only routing hint the old <c>IntegrationMessageLog.TargetSystem</c> column
    /// used to store per row; a real outbox has no per-message target field (a subscriber picks which
    /// event types it cares about), so this is kept purely for the Integration Hub screen's "Route"
    /// column and carries no behavior.</summary>
    public static readonly IReadOnlyDictionary<string, string> DisplayTargetSystem = new Dictionary<string, string>
    {
        [EmployeeCreated] = "Identity/EMR",
        [EmployeeActivated] = "Identity/EMR",
        [EmployeeTerminated] = "Identity/EMR",
        [EmployeeTransferred] = "EMR/HIS",
        [CredentialExpired] = "EMR/HIS",
        [PrivilegeSuspended] = "EMR/HIS",
        [PayrollFinalized] = "Finance",
    };
}
