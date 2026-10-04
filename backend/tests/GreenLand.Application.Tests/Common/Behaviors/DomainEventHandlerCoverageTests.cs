using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Messaging;
using GreenLand.Domain.Common;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Which domain events are published to nobody (HIS-186).
///
/// <para>
/// <b>Why publishing to nobody is silent.</b> <c>DispatchDomainEventsInterceptor</c> collects every
/// <c>AuditableEntity</c> carrying events in <c>SavedChangesAsync</c> and publishes each through MediatR as
/// <c>DomainEventNotification&lt;T&gt;</c>. <b>There is no outbox on this path</b>, so a publish with zero
/// handlers is a no-op: raised, wrapped, dispatched, received by nothing. No error, no log line, no failing
/// test — the seam looks built from the inside.
/// </para>
///
/// <para>
/// <b>Why this is reflection and not a grep.</b> The count was estimated at four from outside the build.
/// <c>grep -c ': IDomainEvent'</c> reports 145 <em>lines</em> while a single-line regex finds 58 <em>type
/// names</em>, because most declarations span lines — so "four" was four of the 58 that happened to be
/// visible. Asked of the built assembly, the answer is <b>145 events, 140 handled, 5 unhandled</b>: the
/// estimate missed <c>SurgeryCaseBookedDomainEvent</c>, which is a fourth clinical milestone.
/// </para>
///
/// <para>
/// <b>The list below is names with reasons, not an inferred set</b>, the way <c>CdsAlertFatigueRuleTests</c>
/// names the alert kinds with no rule stream. The test fails both when the population grows <em>and</em>
/// when a listed event gains a handler and is left listed, so an entry cannot outlive its reason.
/// </para>
/// </summary>
public sealed class DomainEventHandlerCoverageTests
{
    /// <summary>
    /// Events deliberately raised with no subscriber, each with the reason and — where it is not this
    /// codebase's call — who has to decide.
    /// </summary>
    private static readonly Dictionary<string, string> KnownEventsWithNoHandler = new(StringComparer.Ordinal)
    {
        ["EmployeePositionChangedDomainEvent"] =
            "By design, and the event says so itself: its doc comment calls it \"purely a technical 'this field "
            + "changed' signal\" and points at EmployeeTransferredDomainEvent for the business-semantic event a "
            + "real transfer raises. That one IS handled (EmployeeTransferredIntegrationEventHandler), so the "
            + "pair is working as described -- a low-level signal available to a future consumer, and a "
            + "business event with one today. Nothing to fix.",

        ["LaborStartedDomainEvent"] =
            "CLINICAL DECISION, NOT A CODE ONE. Labour starting is a seam with no consumer: what should happen "
            + "-- notify the on-call obstetrician, open a partogram, page the neonatal team -- is a question for "
            + "a clinician, and inventing an answer here would ship a workflow nobody asked for. Deleting it "
            + "would discard a deliberate seam. Escalated instead.",

        ["DeliveryRecordedDomainEvent"] =
            "CLINICAL DECISION. Same as labour starting, one step later: a recorded delivery is exactly the "
            + "point at which a newborn record, a birth notification or a postnatal pathway might begin, and "
            + "which of those belongs here is not a decision to make from the event's shape.",

        ["SurgeryCaseBookedDomainEvent"] =
            "CLINICAL DECISION, and the one the grep-based estimate missed entirely. A booked case is the "
            + "natural trigger for theatre-list publication, pre-operative checklists and material reservation "
            + "-- the last of which already exists as its own command (ReserveProcedureMaterialsCommand), so "
            + "wiring it here would duplicate a decision a human makes deliberately today.",

        ["SurgeryCaseCompletedDomainEvent"] =
            "CLINICAL DECISION. Completion could close the theatre slot, trigger specimen tracking or start a "
            + "post-operative order set. It carries the case, the patient and the procedure name, so it is "
            + "ready for a consumer as soon as somebody says what the consumer should do.",

        ["PharmacyAuthorizationCancelledDomainEvent"] =
            "AUTHORITY DECISION, and this test is what surfaced it -- HIS-209 added the event and the "
            + "filtered Verify could not see this guard. The consumer a withdrawal wants is obvious: "
            + "StartPharmacyAuthorizationWorkflowHandler starts a platform WorkflowInstance for a submitted "
            + "request, so withdrawing one should close that instance rather than leave an approver holding a "
            + "task for a request that no longer exists. What is NOT decided is by whose authority. The "
            + "complete cancellation shape already exists as CancelWorkflowInstanceCommand -- it closes open "
            + "tasks, active steps and pending timers and writes a WorkflowCancelled audit event -- but it is "
            + "IRequirePermission on workflow:instances:cancel, an ADMINISTRATIVE grant. Sending it from this "
            + "handler would check it against the withdrawing pharmacist, who does not hold it; marking it "
            + "ISystemDispatchedRequest so it passes unchecked changes the security posture of an "
            + "administrative command, which is not a call to make from an event's shape. Duplicating its "
            + "forty lines inside pharmacy is the other option and is worse. NOTE the estate has no "
            + "established answer to copy: PharmacyAuthorizationDecidedDomainEvent does not close the "
            + "instance either -- its only handler is ApprovedFormularyChangeProjector -- so a decided "
            + "request leaves the same instance open today. Escalated rather than guessed; the event itself is "
            + "correct and attributable (it carries who withdrew it, which a controlled-substance withdrawal "
            + "needs) and nothing about the withdrawal path is broken without it.",
    };

    [Fact]
    public void EveryDomainEvent_IsEitherHandled_OrListedWithAReason()
    {
        var domainAssembly = typeof(IDomainEvent).Assembly;
        var applicationAssembly = typeof(IAuditableAction).Assembly;

        var events = domainAssembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IDomainEvent).IsAssignableFrom(type))
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .ToList();

        // A population this size is the point of the test: if the selector broke, the assertion below would
        // pass over an empty set.
        Assert.True(events.Count >= 140, $"Only {events.Count} domain events were found; the selector is wrong.");

        var handled = applicationAssembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .SelectMany(type => type.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(INotificationHandler<>))
            .Select(i => i.GetGenericArguments()[0])
            .Where(n => n.IsGenericType && n.GetGenericTypeDefinition() == typeof(DomainEventNotification<>))
            .Select(n => n.GetGenericArguments()[0])
            .ToHashSet();

        var unhandled = events.Where(type => !handled.Contains(type)).Select(type => type.Name).ToList();

        var unexcused = unhandled.Where(name => !KnownEventsWithNoHandler.ContainsKey(name)).ToList();

        Assert.True(
            unexcused.Count == 0,
            "These domain events are raised, wrapped and dispatched to nobody -- there is no outbox on this "
            + "path, so the publish is a no-op and nothing reports it. Give each a handler, delete it, or add "
            + $"it to {nameof(KnownEventsWithNoHandler)} with a reason: {string.Join(", ", unexcused)}");

        // The other direction: an entry that has since gained a handler must come off the list, or the list
        // stops describing the code.
        var listedButHandled = KnownEventsWithNoHandler.Keys.Where(name => !unhandled.Contains(name)).ToList();

        Assert.True(
            listedButHandled.Count == 0,
            "These events now have a handler but are still listed as having none -- remove them, so the list "
            + $"keeps meaning what it says: {string.Join(", ", listedButHandled)}");

        var vanished = KnownEventsWithNoHandler.Keys
            .Where(name => events.All(type => type.Name != name))
            .ToList();

        Assert.True(
            vanished.Count == 0,
            $"These listed events no longer exist: {string.Join(", ", vanished)}");
    }

    [Fact]
    public void AnEmptyHandlerWouldNotSatisfyThisGuard_WhichIsWhyTheListExistsInstead()
    {
        // Stated as a test because it is the trap this guard invites: an empty INotificationHandler makes the
        // count zero and changes nothing about the system. An event nobody needs is better deleted than
        // subscribed to by a no-op, and one whose consumer is a clinical decision belongs on the list until
        // somebody makes that decision. So the list is the honest state, and this asserts it is not empty --
        // an empty list here would mean somebody had "fixed" five events with five no-ops.
        Assert.NotEmpty(KnownEventsWithNoHandler);

        Assert.All(
            KnownEventsWithNoHandler,
            entry => Assert.True(
                entry.Value.Length > 80,
                $"{entry.Key}'s reason is too short to be a reason a reviewer could disagree with."));
    }
}
