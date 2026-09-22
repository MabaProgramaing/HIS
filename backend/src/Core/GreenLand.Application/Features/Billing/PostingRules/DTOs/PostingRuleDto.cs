namespace GreenLand.Application.Features.Billing.PostingRules.DTOs;

public sealed record PostingRuleDto(
    Guid Id,
    string Event,
    Guid? DebitAccountId,
    string? DebitAccountCode,
    Guid? CreditAccountId,
    string? CreditAccountCode,
    Guid? TaxAccountId,
    string? TaxAccountCode,
    bool IsActive);

public sealed record PostingRuleEventDto(string Event, string Description);
