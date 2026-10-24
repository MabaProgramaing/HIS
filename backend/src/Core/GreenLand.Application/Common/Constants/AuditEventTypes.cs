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
    public const string RoleUpdated = "identity.role.updated";
    public const string RoleDeleted = "identity.role.deleted";
    public const string AppUserUpdated = "identity.app_user.updated";
    public const string AppUserActivated = "identity.app_user.activated";
    public const string AppUserDeactivated = "identity.app_user.deactivated";
    public const string MfaChallengeIssued = "auth.mfa.challenge_issued";
    public const string MfaVerificationSucceeded = "auth.mfa.verification_succeeded";
    public const string MfaVerificationFailed = "auth.mfa.verification_failed";
    public const string MfaRecoveryCodeUsed = "auth.mfa.recovery_code_used";
    public const string MfaEnabled = "auth.mfa.enabled";
    public const string MfaDisabled = "auth.mfa.disabled";
    public const string PasswordChanged = "auth.password.changed";
    public const string PasswordResetRequested = "auth.password.reset_requested";
    public const string PasswordResetCompleted = "auth.password.reset_completed";
    public const string SessionRevoked = "auth.session.revoked";
    public const string SessionRevokedOthers = "auth.session.revoked_others";
    public const string SessionRevokedAll = "auth.session.revoked_all";
    public const string SessionMarkedCompromised = "auth.session.marked_compromised";
    public const string SessionTimedOut = "auth.session.timed_out";
    public const string PasskeyRegistered = "auth.passkey.registered";
    public const string PasskeyDeleted = "auth.passkey.deleted";
    public const string PasskeyLoginSucceeded = "auth.passkey.login_succeeded";
    public const string PasskeyLoginFailed = "auth.passkey.login_failed";
    public const string FiscalYearReopened = "billing.fiscal_year.reopened";
    public const string FiscalPeriodReopened = "billing.fiscal_period.reopened";

    /// <summary>First HR-business-data-access event type in this catalog -- everything above is
    /// identity/auth-only. Spec §177 requires logging access to sensitive employee documents.</summary>
    public const string HrDocumentDownloaded = "hr.document.downloaded";

    /// <summary>Recorded whenever a caller who holds <c>hr:disciplinary:case-notes:read</c> actually reads a
    /// disciplinary case's free-text notes (spec §204 case notes security) -- never recorded for a caller
    /// without that permission, since they never see the notes' real content.</summary>
    public const string HrDisciplinaryCaseNotesViewed = "hr.disciplinary.case-notes.viewed";

    /// <summary>Recorded whenever a caller who holds <c>hr:occupational-health:details:read</c> actually
    /// reads an occupational health assessment's free-text detail fields (spec §82 minimized-vs-detailed
    /// access) -- never recorded for a caller without that permission, since they never see the real
    /// content.</summary>
    public const string HrOccupationalHealthDetailsViewed = "hr.occupational-health.details.viewed";

    /// <summary>Recorded whenever a caller who holds <c>hr:grievances:restricted:read</c> actually reads a
    /// grievance classified <c>ConfidentialityLevel.Restricted</c>'s free-text fields or its investigation
    /// notes -- never recorded for a caller without that permission, since they never see the real content.</summary>
    public const string HrGrievanceRestrictedContentViewed = "hr.grievance.restricted-content.viewed";

    /// <summary>Recorded whenever any HR report (spec §106-115) is exported as a file (<c>?format=csv</c>)
    /// rather than viewed as JSON -- a report export is data leaving the system in a portable form, the
    /// specific action the P2 gap-analysis finding "exports are unaudited" calls out, distinct from ordinary
    /// on-screen report reads which stay out of scope for this log by design (see <c>IAuditableAction</c>'s
    /// own doc comment).</summary>
    public const string HrReportExported = "hr.report.exported";

    /// <summary>An inventory list exported as a file (<c>?format=csv</c>): the filtered, facility-scoped rows leaving the
    /// system in portable form, with the endpoint, the query string and the row count in the metadata.</summary>
    public const string InventoryExport = "inventory.export";
    public const string BillingExport = "billing.export";

    /// <summary>A shared/admin list (e.g. Users, Roles) exported as a file (<c>?format=csv</c>), same reasoning as <see cref="InventoryExport"/>.</summary>
    public const string SharedExport = "shared.export";
}

public static class AuditResults
{
    public const string Success = "Success";
    public const string Failure = "Failure";
}
