using System.Reflection;
using GreenLand.Application.Common.Messaging;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Regression guard for spec §31 row-level report scoping: scans every query in the Application assembly
/// for the exact shape that motivated it (a report query with a client-facing <c>Guid? FacilityId</c>
/// property) and fails if one is missing <see cref="IFacilityScopedReportQuery"/>. This is not a
/// hypothetical risk -- wiring up the other 6 report queries first caught exactly one command missing the
/// marker (<c>ReturnCompensationChangeRequestForModificationCommand</c>, via
/// <see cref="ApproverIdentityCoverageTests"/>'s equivalent guard), and wiring up this feature itself missed
/// <c>GetEmployeeReportQuery</c> -- the very query used as the reference example -- undetected until a live
/// end-to-end check against the real API, because a handler-level unit test that sets FacilityId directly
/// via an object initializer can't tell the difference between "the behavior set this" and "the test did."
/// </summary>
public sealed class FacilityScopeCoverageTests
{
    [Fact]
    public void EveryReportQueryWithAFacilityIdProperty_ImplementsIFacilityScopedReportQuery()
    {
        var assembly = typeof(IRequirePermission).Assembly;

        var offenders = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => typeof(IRequirePermission).IsAssignableFrom(t))
            .Where(IsReportQuery)
            .Where(t => t.GetProperty("FacilityId", typeof(Guid?)) is not null)
            .Where(t => !typeof(IFacilityScopedReportQuery).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "These report queries expose a client-facing Guid? FacilityId but don't implement IFacilityScopedReportQuery, " +
            "so FacilityScopeBehavior never restricts them to the caller's own facility: " + string.Join(", ", offenders));
    }

    /// <summary>
    /// A report query by name <em>or</em> by where it lives. The name alone was the original rule, and it
    /// only holds while everyone keeps calling them <c>...ReportQuery</c> -- a facility-filtered query
    /// added to a Reports folder under any other name would have slipped straight past the guard that
    /// exists precisely because the reference example was missed once already.
    /// </summary>
    private static bool IsReportQuery(Type type) =>
        type.Name.EndsWith("ReportQuery", StringComparison.Ordinal)
        || type.Namespace?.Contains(".Reports.", StringComparison.Ordinal) == true;
}
