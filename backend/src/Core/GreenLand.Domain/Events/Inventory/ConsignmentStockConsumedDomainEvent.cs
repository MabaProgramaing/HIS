using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when consigned stock is used and ownership passes to the hospital (spec §22, §36).
///
/// This is the event finance cares about: up to this moment the goods sat on our shelf as the
/// supplier's property and the hospital owed nothing. Consumption is what creates the payable, which
/// is why the price is carried on the event — frozen from the agreement at the moment of use, so a
/// later price change cannot silently re-bill what has already happened.
/// </summary>
public sealed class ConsignmentStockConsumedDomainEvent(
    Guid consignmentConsumptionId,
    Guid consignmentAgreementId,
    Guid itemId,
    Guid warehouseId,
    Guid? stockLotId,
    decimal quantity,
    decimal unitPrice,
    string currencyCode,
    DateTimeOffset consumedAt) : IDomainEvent
{
    public Guid ConsignmentConsumptionId { get; } = consignmentConsumptionId;

    public Guid ConsignmentAgreementId { get; } = consignmentAgreementId;

    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public Guid? StockLotId { get; } = stockLotId;

    public decimal Quantity { get; } = quantity;

    public decimal UnitPrice { get; } = unitPrice;

    public string CurrencyCode { get; } = currencyCode;

    public decimal TotalValue { get; } = quantity * unitPrice;

    public DateTimeOffset ConsumedAt { get; } = consumedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
