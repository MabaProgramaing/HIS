namespace GreenLand.Application.Features.Billing.SalesChannels.DTOs;

public sealed record SalesChannelDto(Guid Id, string Code, string Name, bool IsActive);
