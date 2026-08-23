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
    public const string MfaChallengeIssued = "auth.mfa.challenge_issued";
    public const string MfaVerificationSucceeded = "auth.mfa.verification_succeeded";
    public const string MfaVerificationFailed = "auth.mfa.verification_failed";
    public const string MfaRecoveryCodeUsed = "auth.mfa.recovery_code_used";
    public const string MfaEnabled = "auth.mfa.enabled";
    public const string MfaDisabled = "auth.mfa.disabled";
    public const string PasswordChanged = "auth.password.changed";
}

public static class AuditResults
{
    public const string Success = "Success";
    public const string Failure = "Failure";
}
