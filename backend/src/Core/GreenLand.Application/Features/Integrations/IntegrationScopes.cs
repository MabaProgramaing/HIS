namespace GreenLand.Application.Features.Integrations;

/// <summary>
/// Which permissions an external application may be granted (spec §99 scope-based permissions).
///
/// Only Billing permissions, and never the ones that exist to keep a human in the loop. An API key is a
/// long-lived secret that may sit in a third party's configuration, so it must not be able to approve its
/// own journal entries, override a match variance, reverse a posting, reopen a closed period, cancel a
/// payment, or change who may be paid -- and it can never manage integrations themselves.
/// </summary>
public static class IntegrationScopes
{
    public const string BillingPrefix = "billing:";

    private static readonly string[] HumanOnlyActions =
    [
        ":approve", ":reverse", ":reopen", ":override-match", ":set-status", ":cancel",
    ];

    public static bool IsGrantable(string permissionCode) =>
        permissionCode.StartsWith(BillingPrefix, StringComparison.Ordinal)
        && !HumanOnlyActions.Any(action => permissionCode.EndsWith(action, StringComparison.Ordinal));
}
