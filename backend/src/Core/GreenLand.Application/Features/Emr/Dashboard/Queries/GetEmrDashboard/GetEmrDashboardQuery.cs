using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Dashboard.DTOs;

namespace GreenLand.Application.Features.Emr.Dashboard.Queries.GetEmrDashboard;

public sealed record GetEmrDashboardQuery : IQuery<Result<EmrDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "emr:dashboard:read";
}
