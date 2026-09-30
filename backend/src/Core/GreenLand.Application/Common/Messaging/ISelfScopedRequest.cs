namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// A request that needs no <see cref="IRequirePermission"/> because a permission code could not
/// narrow it any further: it either runs before there is a caller to check (sign-in, token refresh,
/// the forgot/reset password pair, the passkey login exchange) or it acts only on the caller's own
/// row, read from <c>ICurrentUserService.UserId</c> and never from the request -- my notifications,
/// my sessions, my passkeys, my saved report filters, my UI preferences. Two variations count as
/// self-scoped for the same reason: a catalogue read that filters its own output by the caller's
/// permissions (<c>ListReportsQuery</c>), and a router that re-dispatches to permission-gated
/// requests without reading anything itself (<c>ResolvePharmacyScanQuery</c>).
///
/// Declaring it is what keeps <c>PermissionCoverageTests</c> honest: every request is permissioned,
/// system-dispatched (<see cref="ISystemDispatchedRequest"/>) or self-scoped, and one that is none
/// of the three fails the guard instead of silently admitting every signed-in user. Never apply it
/// to a request that takes the subject's id as a parameter -- that is exactly the shape the guard
/// exists to catch.
/// </summary>
public interface ISelfScopedRequest;
