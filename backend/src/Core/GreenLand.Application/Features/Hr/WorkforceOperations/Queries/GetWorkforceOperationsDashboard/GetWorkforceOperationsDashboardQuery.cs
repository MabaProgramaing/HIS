using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforceOperations.DTOs;

namespace GreenLand.Application.Features.Hr.WorkforceOperations.Queries.GetWorkforceOperationsDashboard;

/// <summary>One flat permission spanning coverage/on-call/attendance-exceptions, deliberately not requiring
/// each domain's own read permission -- the same reasoning <c>GetCredentialingReportQuery</c>'s own doc
/// comment gives for Reports sharing one permission: a shift supervisor viewing a live ops view shouldn't
/// need three separate grants.</summary>
public sealed record GetWorkforceOperationsDashboardQuery(Guid? FacilityId = null, Guid? OrgUnitId = null)
    : IQuery<Result<WorkforceOperationsDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-operations:read";
}
