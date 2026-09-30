using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Notifications.Queries.ListMyNotifications;

public sealed record MyNotificationDto(
    Guid Id, string Channel, string AlertType, string Severity, string Title, string Body, DateTimeOffset OccurredAt,
    bool IsRead, string Status, string? StatusDetail);

public sealed record MyNotificationsDto(int Unread, IReadOnlyList<MyNotificationDto> Items);

/// <summary>The caller's own notifications, newest first. The in-app inbox unless another channel is asked for.</summary>
public sealed record ListMyNotificationsQuery(int Limit = 50, bool UnreadOnly = false, bool IncludeOtherChannels = false)
    : IQuery<Result<MyNotificationsDto>>, ISelfScopedRequest;
