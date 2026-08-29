using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffDirectory.DTOs;

namespace GreenLand.Application.Features.Hr.StaffDirectory.Queries.GetDirectReports;

/// <summary>A null <see cref="AsOfDate"/> means today -- the effective-dating support (spec §29) is what
/// lets a caller ask "who reported to this manager on 1 March" instead of only "who reports now."</summary>
public sealed record GetDirectReportsQuery(Guid ManagerEmployeeId, DateOnly? AsOfDate) : IQuery<Result<IReadOnlyList<DirectReportDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:employees:read";
}
