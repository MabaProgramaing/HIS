namespace GreenLand.Application.Features.Hr.HrRequestTypes.DTOs;

public sealed record HrRequestTypeDto(
    Guid Id, string Code, string Name, string? ArabicName, string AllowedInitiator, bool RequiresAttachment, string? Description, bool IsActive);
