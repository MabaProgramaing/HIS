using GreenLand.Application.Common.Messaging;
using Xunit.Abstractions;

namespace GreenLand.Application.Tests.Common.Messaging;

/// <summary>
/// <see cref="ISelfScopedRequest"/> keeps the promise it makes, as far as reflection can see it (HIS-237).
///
/// <para>
/// <b>What the marker does.</b> It has exactly <b>one</b> consumer in the solution —
/// <c>PermissionCoverageTests</c> — and that consumer uses it only to <i>skip</i> the request when checking
/// that every request declares a permission. So the marker's effect is entirely <b>subtractive</b>: it removes
/// its implementors from the one guard that would otherwise ask anything of them, and in exchange its own
/// summary promises that each one <i>"either runs before there is a caller to check … or it acts only on the
/// caller's own rows, resolved from the ambient identity and never from a parameter."</i> <b>Nothing checked
/// that.</b> This is the declared-but-unenforced shape on the interface that decides which requests skip the
/// permission pipeline.
/// </para>
///
/// <para>
/// <b>WHAT THIS GUARD ENFORCES, AND WHAT IT CANNOT.</b> It enforces the mechanically visible half: <b>no
/// implementor declares a parameter that could carry a subject</b>. It <b>cannot</b> see the other half — that
/// a handler resolves its resource <i>through</i> the caller's own rows — because that lives in a handler body.
/// <b>A green run here is not the whole promise.</b> The other half is a reading obligation, and the
/// behavioural tests named in <see cref="EveryResourceIdExceptionHasBehaviouralCoverage"/> are what actually
/// prove effect for the exceptions. This estate's standing lesson applies to this very test: a structural
/// guard proves declaration, only a behavioural test proves behaviour.
/// </para>
///
/// <para>
/// <b>The population is derived, never listed — and that is the whole point of the task.</b> The candidate that
/// banked this counted <b>26</b> implementors; there were <b>35</b> when the block was written, because four
/// declare the interface on a <i>continuation line</i> and a census that greps declaration lines loses them.
/// By the time the task was taken it was <b>37</b>, with <b>five</b> continuation-line sites — the fifth
/// (<c>SetMyPreferredLanguageCommand</c>) added by an ordinary feature task two and a half hours earlier.
/// <b>A hand-kept count of this population has now drifted twice in one day.</b> So this test asserts no
/// literal count: it derives, reports what it found, and refuses an empty result.
/// </para>
///
/// <para>
/// <b>The continuation-line trap, named so the next census does not repeat it.</b> A base list may run onto the
/// next line, so the interface name is not on the line that declares the type:
/// <c>public sealed record ListMyNotificationsQuery(…)</c> then <c>: IQuery&lt;…&gt;, ISelfScopedRequest;</c>.
/// <b>To find every implementor from source, grep for the interface name and subtract nothing</b>
/// (<c>grep -rhoE "[,:] *ISelfScopedRequest"</c> counts occurrences); to find them properly, use reflection as
/// this test does.
/// </para>
/// </summary>
public class SelfScopedRequestGuardTests(ITestOutputHelper output)
{
    /// <summary>
    /// A parameter name that could carry a subject — the person a request acts upon. Any of these on a
    /// self-scoped request means the caller could name somebody else, which is precisely what the marker
    /// promises cannot happen.
    ///
    /// <para>
    /// Deliberately broader than a list of known subject names: <b>anything ending in <c>Id</c></b> is
    /// suspected, and the legitimate resource ids are exempted by name below. A narrow list of
    /// <c>UserId</c>/<c>EmployeeId</c>/<c>PatientId</c> would pass today and would still pass if somebody
    /// added <c>OwnerId</c> or <c>TargetUserId</c> tomorrow, which is the realistic violation.
    /// </para>
    /// </summary>
    private static bool LooksLikeAnId(string parameterName) =>
        parameterName.EndsWith("Id", StringComparison.Ordinal);

    /// <summary>
    /// The exceptions: parameters that name a RESOURCE rather than a subject. Each is legitimate because its
    /// handler looks the resource up scoped to the ambient identity, so naming somebody else's row yields
    /// "not found" rather than access — which is the marker's promise kept, not bypassed.
    ///
    /// <para>
    /// <b>This is an exception list, not the population</b> — the HIS-232 shape. Each entry carries the line
    /// that scopes it, verified by reading the handler rather than by assuming the convention holds.
    /// </para>
    /// </summary>
    private static readonly (string Type, string Parameter, string Why)[] ResourceIdExceptions =
    [
        ("DeletePasskeyCommand", "Id",
            "DeletePasskeyCommandHandler:20 refuses when credential.AppUserId != userId."),
        ("DeleteReportFilterCommand", "Id",
            "DeleteReportFilterCommandHandler:266 filters on f.UserId == userId in the query itself."),
        ("MarkNotificationReadCommand", "Id",
            "MarkNotificationReadCommandHandler:193 filters on n.RecipientId == userId in the query itself."),
        ("MarkMyNotificationsReadCommand", "Id",
            "MarkMyNotificationsReadCommandHandler:18 filters on n.AppUserId == userId before :21 narrows to the id."),
        ("RevokeSessionCommand", "SessionId",
            "RevokeSessionCommandHandler:20 refuses when session.AppUserId != userId."),
        ("MarkSessionCompromisedCommand", "SessionId",
            "MarkSessionCompromisedCommandHandler:21 refuses when session.AppUserId != userId."),
    ];

    private static List<Type> Implementors() =>
        [.. typeof(ISelfScopedRequest).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(typeof(ISelfScopedRequest).IsAssignableFrom)
            .OrderBy(t => t.Name, StringComparer.Ordinal)];

    [Fact]
    public void ThePopulationIsDerivedFromTheAssembly_AndIsNotEmpty()
    {
        var implementors = Implementors();

        // Reported rather than asserted: the count has moved twice in one day and a literal here would be the
        // very defect this test exists to prevent.
        output.WriteLine($"ISelfScopedRequest implementors found by reflection: {implementors.Count}");

        foreach (var type in implementors)
            output.WriteLine($"  {type.Name}");

        // The floor: a reflection query that stopped matching would otherwise pass every check below it.
        Assert.True(
            implementors.Count > 20,
            $"Only {implementors.Count} implementors were found; the reflection query has probably stopped matching.");
    }

    [Fact]
    public void TheContinuationLineImplementorsAreInThePopulation()
    {
        // These five declare the interface on a line that does not declare the type, so a declaration-line
        // census loses them -- which is exactly how 35 was reported as 26. Verified by name because they are
        // the ones a naive count drops.
        string[] continuationLine =
        [
            "ListMyNotificationsQuery",
            "SetMyNotificationPreferencesCommand",
            "LoginCommand",
            "CompletePasskeyLoginCommand",
            "SetMyPreferredLanguageCommand",
        ];

        var found = Implementors().Select(t => t.Name).ToHashSet(StringComparer.Ordinal);

        var missing = continuationLine.Where(name => !found.Contains(name)).ToList();

        Assert.True(
            missing.Count == 0,
            "These implementors declare the marker on a continuation line and are absent from the derived "
            + $"population, so the derivation has narrowed: {string.Join(", ", missing)}");
    }

    [Fact]
    public void NoSelfScopedRequestTakesAParameterThatCouldNameSomebodyElse()
    {
        var exempt = ResourceIdExceptions
            .Select(e => (e.Type, e.Parameter))
            .ToHashSet();

        var offenders = new List<string>();

        foreach (var type in Implementors())
        {
            foreach (var parameter in RequestParameters(type))
            {
                if (!LooksLikeAnId(parameter))
                    continue;

                if (exempt.Contains((type.Name, parameter)))
                    continue;

                offenders.Add($"{type.Name}.{parameter}");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "These ISelfScopedRequest implementors take an id parameter that is not a known caller-scoped "
            + "resource, so the request could name somebody other than the caller -- which is what the marker "
            + "promises cannot happen, and the marker is what exempts it from the permission guard. Either "
            + "resolve the subject from the ambient identity, or (if it names a resource the handler scopes to "
            + "the caller) add it to ResourceIdExceptions with the handler line that scopes it: "
            + string.Join(", ", offenders)
            + ". NOTE: this test cannot see whether a handler actually scopes its lookup -- that half of the "
            + "promise is a reading obligation, not something reflection can check.");
    }

    [Fact]
    public void EveryResourceIdExceptionHasBehaviouralCoverage()
    {
        // The exceptions are the only implementors that accept an id at all, so they are the only ones where
        // "the handler scopes it to the caller" is load-bearing -- and that is the half this file cannot see.
        // Named here so the structural guard points at the behavioural proof instead of implying it covers it.
        (string Type, string Test)[] coverage =
        [
            ("RevokeSessionCommand", "SessionManagementCommandHandlerTests.RevokeSession_OwnedByAnotherUser_ReturnsNotFoundAndDoesNotRevoke"),
            ("MarkSessionCompromisedCommand", "SessionManagementCommandHandlerTests.MarkSessionCompromised_OwnedByAnotherUser_ReturnsNotFound"),
            ("MarkNotificationReadCommand", "NotificationCentreTests.MarkRead_OnSomeoneElsesNotification_IsNotFound"),
            ("MarkMyNotificationsReadCommand", "BillingNotificationEngineTests.TheInbox_IsMineAlone_NewestFirst_WithAnUnreadCount_AndReadingIsMineAlone"),
            ("DeletePasskeyCommand", "DeletePasskeyCommandHandlerTests.AnotherUsersPasskey_IsNotFound_AndIsNotDeleted"),
            ("DeleteReportFilterCommand", "ReportsHubTests.SavedFilters_ArePerUserAndReport_AndANameSavedAgainReplaces"),
        ];

        var named = coverage.Select(c => c.Type).ToHashSet(StringComparer.Ordinal);
        var uncovered = ResourceIdExceptions.Select(e => e.Type).Where(t => !named.Contains(t)).ToList();

        Assert.True(
            uncovered.Count == 0,
            "These resource-id exceptions have no behavioural test named against them, so nothing proves the "
            + $"handler scopes the lookup to the caller: {string.Join(", ", uncovered)}");

        // And every exception carries its reason, so the list cannot grow by assertion alone.
        Assert.All(ResourceIdExceptions, exception =>
            Assert.True(
                exception.Why.Length > 30,
                $"{exception.Type}.{exception.Parameter} needs the handler line that scopes it, not just an entry."));
    }

    /// <summary>
    /// The parameter names a request can be constructed with. Records carry them on the primary constructor,
    /// so the longest constructor is the right one to read; a parameterless request yields nothing.
    /// </summary>
    private static IEnumerable<string> RequestParameters(Type type) =>
        type.GetConstructors()
            .OrderByDescending(c => c.GetParameters().Length)
            .FirstOrDefault()
            ?.GetParameters()
            .Select(p => p.Name ?? string.Empty)
        ?? [];
}
