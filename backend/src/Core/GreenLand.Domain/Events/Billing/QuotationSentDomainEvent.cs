using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Billing;

/// <summary>The approval seam for quotations (spec §16 "Quotation Approval"): raised when a quotation is sent, so a
/// published approval workflow can hold it back until approved.</summary>
public sealed class QuotationSentDomainEvent(Guid quotationId, string number, int revision, Guid customerId, decimal total) : IDomainEvent
{
    public Guid QuotationId { get; } = quotationId;

    public string Number { get; } = number;

    public int Revision { get; } = revision;

    public Guid CustomerId { get; } = customerId;

    public decimal Total { get; } = total;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
