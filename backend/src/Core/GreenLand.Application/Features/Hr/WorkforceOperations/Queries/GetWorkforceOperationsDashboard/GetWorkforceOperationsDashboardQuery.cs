using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforceOperations.DTOs;

namespace GreenLand.Application.Features.Hr.WorkforceOperations.Queries.GetWorkforceOperationsDashboard;

/// <summary>One flat permission spanning coverage/on-call/attendance-exceptions, deliberately not requiring
/// each domain's own read permission -- the same reasoning <c>GetCredentialingReportQuery</c>'s own doc
/// comment gives for Reports sharing one permission: a shift supervisor viewing a live ops view shouldn't
/// need three separate grants.</summary>
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.",
    Pending = true)]
public sealed record GetWorkforceOperationsDashboardQuery(Guid? FacilityId = null, Guid? OrgUnitId = null)
    : IQuery<Result<WorkforceOperationsDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-operations:read";
}
