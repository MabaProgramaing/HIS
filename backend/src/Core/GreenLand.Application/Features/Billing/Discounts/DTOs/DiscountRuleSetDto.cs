using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Discounts.DTOs;

public sealed record DiscountRuleDto(
    Guid Id,
    int SortOrder,
    DiscountStage Stage,
    InvoiceDiscountType ValueType,
    decimal Value,
    Guid? ItemId,
    string? ItemCode,
    Guid? ItemCategoryId,
    string? ItemCategoryCode,
    decimal MinimumQuantity,
    decimal MinimumAmount);

public sealed record DiscountRuleSetDto(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    DiscountKind Kind,
    DiscountDirection Direction,
    DiscountApplication Application,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    Guid? CustomerId,
    string? CustomerCode,
    Guid? CustomerGroupId,
    string? CustomerGroupCode,
    Guid? SupplierId,
    string? SupplierCode,
    Guid? ContractId,
    string? ContractCode,
    bool IsActive,
    IReadOnlyList<DiscountRuleDto> Rules);

/// <param name="IsConfigured">False when no policy has been saved and the spec §43 default is in force.</param>
public sealed record DiscountCalculationPolicyDto(
    DiscountDirection Direction,
    DiscountStage FirstStage,
    DiscountStage SecondStage,
    DiscountStage ThirdStage,
    DiscountTaxBase TaxBase,
    bool IsConfigured);
