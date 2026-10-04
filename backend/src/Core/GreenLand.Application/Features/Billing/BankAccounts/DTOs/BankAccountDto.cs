namespace GreenLand.Application.Features.Billing.BankAccounts.DTOs;

public sealed record BankAccountDto(
    Guid Id,
    string Code,
    string Name,
    string BankName,
    string AccountNumber,
    string? Iban,
    string? Swift,
    Guid GlAccountId,
    string GlAccountCode,
    string GlAccountName,
    bool IsActive,
    Guid? CompanyId = null,
    string? CurrencyCode = null);
