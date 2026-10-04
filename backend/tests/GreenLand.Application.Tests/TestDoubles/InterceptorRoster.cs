using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Pharmacy.Integration;
using GreenLand.Persistence.Interceptors;
using MediatR;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// The one place a test says which save-changes interceptors it runs with (HIS-228).
///
/// <para>
/// <b>Why this exists.</b> Production registers five interceptors in
/// <c>Persistence/DependencyInjection.cs</c>. Before this, <b>eight test call sites each built their own
/// list</b> and <b>not one of them matched production</b>, so there was no configuration under test that
/// looked like the deployed one. HIS-144 already reported the shape of this — <i>"a guard registered only in
/// production DI passed 810/810 and proved nothing"</i> — and its remedy, "remember to update three
/// registration sites", is the kind of instruction that decays: there were nine sites by the time anyone
/// counted.
/// </para>
///
/// <para>
/// <b>So the rule is composed, not remembered.</b> Every test context builds from <see cref="Production"/>.
/// A test that genuinely needs less asks for it with <see cref="Without"/> and says in a comment what it is
/// excluding and why — an omission is then a decision on the record, greppable, rather than a list that
/// drifted.
/// </para>
///
/// <para>
/// <b>Order is load-bearing and is production's order.</b> The two guards run first so a phantom row is
/// refused before the audit interceptor stamps it and before the outbox stages a message announcing a change
/// that will not happen; <see cref="OutboxSavingChangesInterceptor"/> must precede
/// <see cref="DispatchDomainEventsInterceptor"/>, because that one clears the aggregates' events in
/// <c>SavedChanges</c> and the outbox needs to see them first. <c>InterceptorRosterTests</c> asserts both.
/// </para>
/// </summary>
public static class InterceptorRoster
{
    /// <summary>
    /// The production roster, in production order. Every dependency defaults to the test double the fixtures
    /// already use; a caller with a real container passes its own so the interceptors share that scope.
    /// </summary>
    public static ISaveChangesInterceptor[] Production(
        ICurrentUserService? currentUser = null,
        IDateTimeProvider? clock = null,
        IPublisher? publisher = null,
        IOutboxStaging? staging = null,
        ICorrelationContext? correlation = null,
        IEnumerable<IIntegrationEnvelopeSource>? envelopeSources = null)
    {
        currentUser ??= new FakeCurrentUserService();

        return
        [
            new ChildInsertGuardInterceptor(),
            new DispenseLineAllocationGuardInterceptor(),
            new AuditableEntitySaveChangesInterceptor(currentUser, clock ?? new FakeDateTimeProvider()),
            new OutboxSavingChangesInterceptor(
                staging ?? new OutboxStaging(),
                // Both modules that publish integration events. A source that is absent cannot stage, so
                // leaving one out would silently narrow what the fixture path exercises.
                envelopeSources ?? [new InventoryEnvelopeSource(), new PharmacyEnvelopeSource()],
                correlation ?? new FakeCorrelationContext(),
                currentUser),
            new DispatchDomainEventsInterceptor(publisher ?? new NoOpPublisher()),
        ];
    }

    /// <summary>
    /// The production roster built from a container, for the tests that wire a real one. Each dependency is
    /// taken from the container when it is registered and falls back to the same default as
    /// <see cref="Production(ICurrentUserService, IDateTimeProvider, IPublisher, IOutboxStaging, ICorrelationContext, IEnumerable{IIntegrationEnvelopeSource})"/>
    /// when it is not, so a test that registers only what it needs still gets all five interceptors.
    /// </summary>
    public static ISaveChangesInterceptor[] Production(IServiceProvider services)
    {
        var sources = services.GetServices<IIntegrationEnvelopeSource>().ToArray();

        return Production(
            currentUser: services.GetService<ICurrentUserService>(),
            clock: services.GetService<IDateTimeProvider>(),
            publisher: services.GetService<IPublisher>(),
            staging: services.GetService<IOutboxStaging>(),
            correlation: services.GetService<ICorrelationContext>(),
            // A container with no source registered gets the default pair rather than none: an empty source
            // list stages nothing, which would look like a passing test and exercise nothing.
            envelopeSources: sources.Length > 0 ? sources : null);
    }

    /// <summary>
    /// The roster minus the named interceptors. <b>Every call site must say in a comment why the excluded one
    /// is wrong for that test</b> — this exists to make a subset explicit, not convenient.
    /// </summary>
    public static ISaveChangesInterceptor[] Without(this ISaveChangesInterceptor[] roster, params Type[] excluded) =>
        [.. roster.Where(i => !excluded.Contains(i.GetType()))];

    /// <summary>The roster with extra interceptors appended — a counter or a spy the test owns.</summary>
    public static ISaveChangesInterceptor[] And(this ISaveChangesInterceptor[] roster, params ISaveChangesInterceptor[] extra) =>
        [.. roster, .. extra];
}
