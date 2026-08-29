namespace GreenLand.Application.Features.Hr.OrgUnits.DTOs;

public sealed record OrgUnitParentHistoryDto(Guid Id, Guid? ParentId, string? ParentName, DateOnly EffectiveFrom);
