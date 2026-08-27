namespace GreenLand.Application.Features.Hr.ServiceDesk.DTOs;

public sealed record HrTicketDto(
    Guid Id,
    string TicketNumber,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string Category,
    string Priority,
    string Subject,
    string Description,
    DateOnly DueBy,
    Guid? AssignedAgentEmployeeId,
    string? AssignedAgentName,
    string Status,
    string? EscalationReason,
    string? ResolutionNotes,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset CreatedAt);

public sealed record TicketCommentDto(
    Guid Id,
    Guid TicketId,
    Guid? AuthorEmployeeId,
    string AuthorName,
    string Body,
    DateTimeOffset CreatedAt);
