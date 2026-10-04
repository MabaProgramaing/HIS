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
    /// <summary>
    /// <b>The population is every request that could be scoped, not every request that happens to be named
    /// like one (HIS-150).</b>
    ///
    /// <para>
    /// The old rule was "<c>IRequirePermission</c>, <b>and</b> named <c>*ReportQuery</c> or living under a
    /// <c>.Reports.</c> namespace". Both halves are naming conventions that nothing enforces, so a type
    /// that follows the <em>rule</em> but not the <em>habit</em> was invisible to the guard meant to cover
    /// it. That is not hypothetical twice over: <c>GlobalSearchQuery</c> implements the marker correctly
    /// and the old filter could not see it, and <c>ListEmployeesQuery</c> exposes a client-facing
    /// <c>Guid? FacilityId</c>, implements no marker at all, and was likewise invisible.
    /// </para>
    ///
    /// <para>
    /// So the population is now defined by the <b>shape that matters</b> — a permission-gated request with
    /// a client-facing <c>Guid? FacilityId</c> — and every member must answer, one of three ways:
    /// <see cref="IFacilityScopedReportQuery"/>, <c>IInventoryFacilityScopedQuery</c>, or
    /// <see cref="CrossFacilityByDesignAttribute"/> with a reason.
    /// </para>
    /// </summary>
    [Fact]
    public void EveryQueryWithAFacilityIdProperty_SaysHowItIsScoped()
    {
        var unclassified = Population()
            .Where(t => !typeof(IFacilityScopedReportQuery).IsAssignableFrom(t))
            .Where(t => t.GetCustomAttribute<CrossFacilityByDesignAttribute>(inherit: false) is null)
            .Select(t => t.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(unclassified.Count == 0,
            $"These {unclassified.Count} permission-gated requests expose a client-facing Guid? FacilityId but say nothing about "
            + "how it is scoped, so FacilityScopeBehavior never restricts them and nobody has decided whether it should. "
            + "Implement IFacilityScopedReportQuery (or IInventoryFacilityScopedQuery), or declare "
            + "[CrossFacilityByDesign(\"why\")]: "
            + string.Join(", ", unclassified));
    }

    /// <summary>
    /// The old guard is kept as well, unchanged in meaning. It is a strictly narrower question, and a
    /// widened guard that accidentally stopped asking the original one would be a regression nobody saw.
    /// </summary>
    [Fact]
    public void EveryReportQueryWithAFacilityIdProperty_ImplementsIFacilityScopedReportQuery()
    {
        var offenders = Population()
            .Where(IsReportQuery)
            .Where(t => !typeof(IFacilityScopedReportQuery).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "These report queries expose a client-facing Guid? FacilityId but don't implement IFacilityScopedReportQuery, " +
            "so FacilityScopeBehavior never restricts them to the caller's own facility: " + string.Join(", ", offenders));
    }

    /// <summary>
    /// <b>The demonstration the acceptance asks for: the old guard cannot see what the new one can.</b>
    ///
    /// <para>
    /// Renaming a type to prove this would be a change to production code for a test's benefit, so the
    /// proof is done the honest way instead — by asking both questions of the real assembly and showing
    /// the answers differ. Every type listed here is one the old name-and-namespace filter did not
    /// examine at all. If this ever fails with an empty set, the two guards have converged and the
    /// widened one has stopped earning its keep.
    /// </para>
    /// </summary>
    [Fact]
    public void TheOldNameFilter_CannotSeeMostOfThePopulation()
    {
        var population = Population().ToList();
        var visibleToOldFilter = population.Where(IsReportQuery).ToList();

        Assert.NotEmpty(population);
        Assert.True(visibleToOldFilter.Count < population.Count,
            "the widened population is no bigger than the old name-filtered one, so widening it changed nothing");

        // ListEmployeesQuery is the concrete case: a client-facing facility filter, no marker, and outside
        // the old filter's reach entirely. See this task's LOG entry for what that means in practice.
        var invisible = population.Except(visibleToOldFilter).Select(t => t.Name).ToList();
        Assert.Contains("ListEmployeesQuery", invisible);
    }

    /// <summary>
    /// Every by-design declaration carries a real reason. An empty string would satisfy the compiler and
    /// tell a later reviewer nothing, which is the failure mode this attribute exists to prevent.
    /// </summary>
    [Fact]
    public void EveryCrossFacilityByDesignDeclaration_GivesAReason()
    {
        var reasonless = Population()
            .Select(t => (Type: t, Attribute: t.GetCustomAttribute<CrossFacilityByDesignAttribute>(inherit: false)))
            .Where(x => x.Attribute is not null && string.IsNullOrWhiteSpace(x.Attribute!.Reason))
            .Select(x => x.Type.FullName)
            .ToList();

        Assert.True(reasonless.Count == 0,
            "These declare [CrossFacilityByDesign] with no reason, which reads the same as nobody having decided: "
            + string.Join(", ", reasonless));
    }

    /// <summary>
    /// <b>The backlog, as a number in a test result rather than a paragraph nobody opens.</b>
    ///
    /// <para>
    /// Most of this population is genuinely cross-facility. A minority are ordinary reads over people,
    /// money and analytics that almost certainly should be facility-scoped, are not, and have not been
    /// decided either way — those declare <c>Pending = true</c>. This test does not fail on them, because
    /// failing would mean the classification pass could not ship; it prints them, so the follow-on has a
    /// list it did not have to go looking for. <b>If the count ever goes UP, a new query joined the
    /// backlog instead of deciding.</b>
    /// </para>
    /// </summary>
    [Fact]
    public void TheUndecidedOnes_AreCountedRatherThanBlendedIntoTheDeliberateOnes()
    {
        var pending = Population()
            .Select(t => (t, Attribute: t.GetCustomAttribute<CrossFacilityByDesignAttribute>(inherit: false)))
            .Where(x => x.Attribute is { Pending: true })
            .Select(x => x.t.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        // 21 at the time of HIS-150. The assertion is an upper bound, not equality: deciding one and
        // removing its Pending flag should not fail this test, adding a twenty-second should.
        Assert.True(pending.Count <= 21,
            $"{pending.Count} requests defer their facility-scoping decision, up from the 21 HIS-150 recorded. "
            + "A new one joined the backlog instead of deciding: " + string.Join(", ", pending));
    }

    /// <summary>
    /// The shape that matters: a permission-gated request exposing a client-facing <c>Guid? FacilityId</c>.
    /// No name filter, no namespace filter — those are the habits that let types hide.
    /// </summary>
    private static IEnumerable<Type> Population() =>
        typeof(IRequirePermission).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => typeof(IRequirePermission).IsAssignableFrom(t))
            .Where(t => t.GetProperty("FacilityId", typeof(Guid?)) is not null);

    /// <summary>
    /// A report query by name <em>or</em> by where it lives — the OLD population rule, kept only so
    /// <see cref="EveryReportQueryWithAFacilityIdProperty_ImplementsIFacilityScopedReportQuery"/> and
    /// <see cref="TheOldNameFilter_CannotSeeMostOfThePopulation"/> can still ask the narrower question.
    /// </summary>
    private static bool IsReportQuery(Type type) =>
        type.Name.EndsWith("ReportQuery", StringComparison.Ordinal)
        || type.Namespace?.Contains(".Reports.", StringComparison.Ordinal) == true;
}
