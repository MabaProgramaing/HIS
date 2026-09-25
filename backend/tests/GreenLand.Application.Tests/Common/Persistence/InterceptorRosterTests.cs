using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Persistence;
using GreenLand.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GreenLand.Application.Tests.Common.Persistence;

/// <summary>
/// The shared roster is the production roster (HIS-228).
///
/// <para>
/// <see cref="InterceptorRoster"/> closes the drift that exists today; this closes the drift that comes
/// <b>next</b>. An author who writes a sixth interceptor and registers it in
/// <c>Persistence/DependencyInjection.cs</c> alone has, historically, left every test running without it —
/// which is how a guard came to pass 810 of 810 while exercising nothing.
/// </para>
/// </summary>
public class InterceptorRosterTests
{
    [Fact]
    public void EveryInterceptorProductionRegisters_IsInTheSharedRoster()
    {
        var inProduction = typeof(ApplicationDbContext).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(typeof(ISaveChangesInterceptor).IsAssignableFrom)
            .Select(t => t.Name)
            .OrderBy(n => n, StringComparer.Ordinal);

        var inRoster = InterceptorRoster.Production()
            .Select(i => i.GetType().Name)
            .OrderBy(n => n, StringComparer.Ordinal);

        // Names, not types, so the failure message reads as a list rather than as assembly-qualified noise.
        Assert.Equal(inProduction, inRoster);
    }

    [Fact]
    public void TheOutboxInterceptorRunsBeforeTheDomainEventDispatcher()
    {
        // Not style: DispatchDomainEventsInterceptor clears the aggregates' events in SavedChanges, and the
        // outbox interceptor needs to see them first. Its own summary says so; nothing enforced it.
        var order = InterceptorRoster.Production().Select(i => i.GetType()).ToList();

        Assert.True(
            order.IndexOf(typeof(OutboxSavingChangesInterceptor)) < order.IndexOf(typeof(DispatchDomainEventsInterceptor)),
            "The outbox interceptor must be registered before the domain-event dispatcher.");
    }

    [Fact]
    public void TheGuardsRunBeforeAnythingThatWritesOrStages()
    {
        // The reason production orders them first, in its own words: a phantom row is refused before the
        // audit interceptor stamps it and rotates a token on it, and before the outbox stages a message
        // announcing a change that will not happen.
        var order = InterceptorRoster.Production().Select(i => i.GetType()).ToList();
        var lastGuard = Math.Max(
            order.IndexOf(typeof(ChildInsertGuardInterceptor)),
            order.IndexOf(typeof(DispenseLineAllocationGuardInterceptor)));

        Assert.True(lastGuard < order.IndexOf(typeof(AuditableEntitySaveChangesInterceptor)));
        Assert.True(lastGuard < order.IndexOf(typeof(OutboxSavingChangesInterceptor)));
    }

    [Fact]
    public void WithoutRemovesExactlyWhatItNames()
    {
        // The escape hatch a genuine subset uses, pinned so it cannot quietly remove more than asked.
        var subset = InterceptorRoster.Production().Without(typeof(OutboxSavingChangesInterceptor));

        Assert.Equal(InterceptorRoster.Production().Length - 1, subset.Length);
        Assert.DoesNotContain(subset, i => i is OutboxSavingChangesInterceptor);
    }
}
