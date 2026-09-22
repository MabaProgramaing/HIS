namespace GreenLand.Application.Features.Billing.Tax.DTOs;

public sealed record TaxGroupMemberDto(Guid Id, Guid TaxCodeId, string TaxCodeCode, decimal TaxCodeRate, int SortOrder, bool IsCompound);

public sealed record TaxGroupDto(Guid Id, string Code, string Name, bool IsActive, IReadOnlyList<TaxGroupMemberDto> Members);
