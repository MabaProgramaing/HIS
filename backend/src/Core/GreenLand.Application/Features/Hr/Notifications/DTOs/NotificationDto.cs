using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Notifications.DTOs;

public sealed record NotificationDto(
    Guid Id,
    string Type,
    string Subject,
    string Body,
    bool IsRead,
    DateTimeOffset? ReadAt,
    DateTimeOffset? SentAt,
    string? ReferenceEntityType,
    Guid? ReferenceEntityId,
    DateTimeOffset CreatedAt);

public sealed record NotificationInboxDto(PagedResult<NotificationDto> Notifications, int UnreadCount);
