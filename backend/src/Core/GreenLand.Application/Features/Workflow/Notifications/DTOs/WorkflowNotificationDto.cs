namespace GreenLand.Application.Features.Workflow.Notifications.DTOs;

public sealed record WorkflowNotificationDto(
    Guid Id,
    string Title,
    string Body,
    string Category,
    Guid? WorkflowInstanceId,
    Guid? TaskId,
    string? DeepLink,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt,
    string? TitleKey = null,
    string? BodyKey = null,
    string? MessageParams = null);
