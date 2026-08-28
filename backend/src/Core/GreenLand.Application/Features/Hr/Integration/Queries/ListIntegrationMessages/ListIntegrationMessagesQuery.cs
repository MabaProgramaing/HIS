using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Integration.DTOs;
using GreenLand.Domain.Entities.Integration;

namespace GreenLand.Application.Features.Hr.Integration.Queries.ListIntegrationMessages;

public sealed record ListIntegrationMessagesQuery(
    string? EventType,
    OutboxMessageStatus? Status,
    Guid? CorrelationId,
    DateTimeOffset? FromDate,
    DateTimeOffset? ToDate,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<IntegrationMessageLogDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:integration-hub:read";
}
