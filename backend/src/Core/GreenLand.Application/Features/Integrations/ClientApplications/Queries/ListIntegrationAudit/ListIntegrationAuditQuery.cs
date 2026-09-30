using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListIntegrationAudit;

public sealed record IntegrationAuditEntryDto(
    Guid Id, Guid? ClientApplicationId, Guid? ApiKeyId, string Event, string Detail, string? Actor, string? IpAddress, DateTimeOffset OccurredAt);

public sealed record ListIntegrationAuditQuery(Guid? ClientApplicationId = null, int Limit = 100)
    : IQuery<Result<IReadOnlyList<IntegrationAuditEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:read";
}
