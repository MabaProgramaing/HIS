namespace GreenLand.Application.Features.Billing.PriceLists.DTOs;

public sealed record PriceListDto(Guid Id, string Code, string Name, Guid CurrencyId, string CurrencyCode, bool IsActive);

public sealed record PriceListLineDto(
    Guid Id,
    Guid PriceListId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    decimal Price,
    decimal MinimumQuantity,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);

public sealed record ResolvedItemPriceDto(Guid ItemId, decimal Quantity, DateOnly AsOfDate, decimal Price, Guid PriceListLineId);
