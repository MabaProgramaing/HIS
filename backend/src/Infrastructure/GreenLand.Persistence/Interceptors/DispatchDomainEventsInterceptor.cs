using System.Reflection;
using GreenLand.Application.Common.Events;
using GreenLand.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GreenLand.Persistence.Interceptors;

/// <summary>
/// Dispatches domain events raised on tracked entities only after SaveChanges has actually
/// committed — never before, so a handler never reacts to a write that could still roll back.
/// </summary>
public sealed class DispatchDomainEventsInterceptor(IPublisher publisher) : SaveChangesInterceptor
{
    private static readonly MethodInfo WrapMethod = typeof(DispatchDomainEventsInterceptor)
        .GetMethod(nameof(Wrap), BindingFlags.NonPublic | BindingFlags.Static)!;

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await DispatchDomainEvents(eventData.Context, cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    private async Task DispatchDomainEvents(DbContext? context, CancellationToken cancellationToken)
    {
        if (context is null)
            return;

        var entitiesWithEvents = context.ChangeTracker.Entries<AuditableEntity>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Count > 0)
            .ToList();

        var domainEvents = entitiesWithEvents.SelectMany(e => e.DomainEvents).ToList();

        foreach (var entity in entitiesWithEvents)
            entity.ClearDomainEvents();

        foreach (var domainEvent in domainEvents)
        {
            var notification = (INotification)WrapMethod
                .MakeGenericMethod(domainEvent.GetType())
                .Invoke(null, [domainEvent])!;

            await publisher.Publish(notification, cancellationToken);
        }
    }

    private static DomainEventNotification<TDomainEvent> Wrap<TDomainEvent>(TDomainEvent domainEvent)
        where TDomainEvent : IDomainEvent => new(domainEvent);
}
