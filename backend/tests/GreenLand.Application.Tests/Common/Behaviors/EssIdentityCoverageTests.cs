using System.Reflection;
using GreenLand.Application.Common.Messaging;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Regression guard for the ESS side of the same identity-spoofing class of bug
/// <see cref="ApproverIdentityCoverageTests"/> guards on the approval side. Every genuine "submit my own
/// request" ESS command (namespace <c>GreenLand.Application.Features.Hr.Ess</c>) resolves the acting employee
/// server-side via <c>ICurrentEmployeeResolver</c> -- confirmed by a full audit of all 17 such commands
/// (2026-08-30) -- rather than trusting a client-supplied identity field, so none of them should ever expose a
/// public <c>Guid</c>/<c>Guid?</c> <c>EmployeeId</c> property. Differently-named fields that legitimately
/// identify someone OTHER than the caller (e.g. <c>EssCreateShiftSwapRequestCommand.TargetEmployeeId</c>, the
/// colleague being proposed to for a swap) are deliberately out of this automatic net, matching
/// <see cref="ApproverIdentityCoverageTests"/>'s own stated reasoning for not name-pattern-matching every
/// identity-shaped field.
/// </summary>
public sealed class EssIdentityCoverageTests
{
    [Fact]
    public void NoEssCommandExposesAClientFacingEmployeeIdProperty()
    {
        var assembly = typeof(IRequirePermission).Assembly;

        var offenders = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.Namespace is not null && t.Namespace.StartsWith("GreenLand.Application.Features.Hr.Ess", StringComparison.Ordinal))
            .Where(t => t.Name.EndsWith("Command", StringComparison.Ordinal))
            .Where(t => t.GetProperty("EmployeeId", typeof(Guid)) is not null || t.GetProperty("EmployeeId", typeof(Guid?)) is not null)
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "These ESS ('submit my own request') commands expose a client-facing EmployeeId property, which " +
            "means the acting employee could be spoofed by any caller with ordinary ESS access instead of being " +
            "resolved server-side via ICurrentEmployeeResolver: " + string.Join(", ", offenders));
    }
}
