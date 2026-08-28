using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a recall goes live (spec §21.3, §36). This is the event clinical systems care about
/// most: blocking the shelf stock is the easy half, and the consumers of this event are the ones that
/// have to work out which patients already received the batch.
/// </summary>
public sealed class ProductRecallActivatedDomainEvent(
    Guid productRecallId,
    string number,
    Guid itemId,
    string source,
    string classification,
    string reason,
    DateTimeOffset activatedAt) : IDomainEvent
{
    public Guid ProductRecallId { get; } = productRecallId;

    public string Number { get; } = number;

    public Guid ItemId { get; } = itemId;

    public string Source { get; } = source;

    /// <summary>Class I means a reasonable probability of serious harm — consumers may escalate on this.</summary>
    public string Classification { get; } = classification;

    public string Reason { get; } = reason;

    public DateTimeOffset ActivatedAt { get; } = activatedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>Raised when every affected unit has been accounted for and the recall is closed.</summary>
public sealed class ProductRecallClosedDomainEvent(
    Guid productRecallId,
    string number,
    Guid itemId,
    decimal totalQuantityBlocked,
    DateTimeOffset closedAt) : IDomainEvent
{
    public Guid ProductRecallId { get; } = productRecallId;

    public string Number { get; } = number;

    public Guid ItemId { get; } = itemId;

    public decimal TotalQuantityBlocked { get; } = totalQuantityBlocked;

    public DateTimeOffset ClosedAt { get; } = closedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when an active recall is withdrawn. Distinct from closure: closed means the recall ran its
/// course, cancelled means it should never have applied, and the blocked stock goes back to available.
/// </summary>
public sealed class ProductRecallCancelledDomainEvent(Guid productRecallId, string number, Guid itemId) : IDomainEvent
{
    public Guid ProductRecallId { get; } = productRecallId;

    public string Number { get; } = number;

    public Guid ItemId { get; } = itemId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
