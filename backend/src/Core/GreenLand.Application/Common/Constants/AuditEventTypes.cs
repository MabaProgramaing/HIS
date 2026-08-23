namespace GreenLand.Application.Common.Constants;

public static class AuditEventTypes
{
    public const string LoginSucceeded = "auth.login.succeeded";
    public const string LoginFailed = "auth.login.failed";
    public const string AccountLocked = "auth.account.locked";
    public const string Logout = "auth.logout";
    public const string RefreshTokenReuseDetected = "auth.refresh_token.reuse_detected";
    public const string RoleAssigned = "identity.role.assigned";
    public const string RoleRemoved = "identity.role.removed";
}

public static class AuditResults
{
    public const string Success = "Success";
    public const string Failure = "Failure";
}
