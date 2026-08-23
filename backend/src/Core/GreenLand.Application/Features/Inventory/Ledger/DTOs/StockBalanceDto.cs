namespace GreenLand.Application.Features.Inventory.Ledger.DTOs;

public sealed record StockBalanceDto(Guid ItemId, Guid WarehouseId, decimal QuantityOnHand);
