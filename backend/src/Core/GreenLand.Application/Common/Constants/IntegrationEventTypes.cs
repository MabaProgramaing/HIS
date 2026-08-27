namespace GreenLand.Application.Common.Constants;

/// <summary>
/// Event-type vocabulary for <c>IntegrationMessageLog</c> rows (spec §136-137) -- the Integration Hub's
/// 7 wired-up HR domain events. <c>EmployeePositionChangedDomainEvent</c> (the lower-level "the position
/// field changed" signal <c>Employee.AssignTo</c> raises for both a plain transfer and a promotion) is
/// deliberately NOT logged here to avoid a redundant second row alongside <see cref="EmployeeTransferred"/>
/// on every real transfer -- it stays available in the domain for a future non-Hub consumer (e.g. a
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
}
