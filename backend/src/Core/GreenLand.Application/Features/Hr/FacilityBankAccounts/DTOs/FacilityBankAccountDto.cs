namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.DTOs;

public sealed record FacilityBankAccountDto(
    Guid Id,
    Guid FacilityId,
    string FacilityName,
    string BankName,
    string AccountNumber,
    string? Iban,
    bool IsActive,
    DateTimeOffset CreatedAt);
