namespace GreenLand.Application.Features.Billing.Discounts.DTOs;

/// <summary>Where an invoice line's discount came from, stage by stage (spec §43). Each "Source" is the
/// code of the discount rule set that gave that stage's amount; null with a non-zero amount means a
/// manual discount.</summary>
public sealed record InvoiceLineDiscountDto(
    Guid? DiscountRuleSetId,
    string? DiscountRuleSetCode,
    decimal LineDiscountAmount,
    string? LineDiscountSource,
    decimal ItemDiscountAmount,
    string? ItemDiscountSource,
    decimal InvoiceDiscountAmount,
    string? InvoiceDiscountSource,
    decimal TaxableAmount);
