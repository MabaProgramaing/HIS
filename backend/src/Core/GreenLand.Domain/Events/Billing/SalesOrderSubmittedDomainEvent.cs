using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Billing;

/// <summary>The approval seam for sales orders: raised on submit so the shared workflow platform can take
/// the decision when an approval definition is published -- the same seam purchase orders use.</summary>
public sealed class SalesOrderSubmittedDomainEvent(Guid salesOrderId, string number, Guid customerId, decimal total) : IDomainEvent
{
    public Guid SalesOrderId { get; } = salesOrderId;

    public string Number { get; } = number;

    public Guid CustomerId { get; } = customerId;

    public decimal Total { get; } = total;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
