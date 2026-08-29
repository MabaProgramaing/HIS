using System.Reflection;
using GreenLand.Application.Common.Messaging;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Regression guard for the ApproverId-spoofing gap fixed by <see cref="ApproverIdentityBehaviorTests"/>:
/// scans every command in the Application assembly for the exact shape that caused it (a permission-gated
/// command with a client-facing <c>Guid ApproverId</c> property) and fails if a future one is added without
/// also implementing <see cref="IRequireCallerAsApprover"/>. Differently-named identity fields (ReviewerId,
/// DecidedByEmployeeId, ...) are deliberately out of this automatic net -- some of those are legitimate
/// "assign this to someone else" fields (e.g. naming who will review an FPPE evaluation later), not a
/// "record who decided just now" field, so they need a human judgment call rather than a name-pattern match.
/// </summary>
public sealed class ApproverIdentityCoverageTests
{
    [Fact]
    public void EveryPermissionGatedCommandWithAnApproverIdProperty_ImplementsIRequireCallerAsApprover()
    {
        var assembly = typeof(IRequirePermission).Assembly;

        var offenders = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => typeof(IRequirePermission).IsAssignableFrom(t))
            .Where(t => t.GetProperty("ApproverId", typeof(Guid)) is not null)
            .Where(t => !typeof(IRequireCallerAsApprover).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "These commands expose a client-facing Guid ApproverId but don't implement IRequireCallerAsApprover, " +
            "so ApproverIdentityBehavior never validates it against the caller's own identity: " +
            string.Join(", ", offenders));
    }
}
