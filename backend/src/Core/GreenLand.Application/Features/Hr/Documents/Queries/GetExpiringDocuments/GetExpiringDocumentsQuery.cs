using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;

namespace GreenLand.Application.Features.Hr.Documents.Queries.GetExpiringDocuments;

/// <summary>Current-version documents expiring within <see cref="DaysAhead"/> days -- the "expiry
/// alerts" requirement from spec §93, exposed the same pull-based way as contract expiry (spec §19)
/// since the notification/escalation engine doesn't exist yet.</summary>
public sealed record GetExpiringDocumentsQuery(int DaysAhead = 30, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<EmployeeDocumentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:documents:read";
}
