using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalAlerts.DTOs;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.Queries.GetActiveAlertWorklist;

public sealed record GetActiveAlertWorklistQuery : IQuery<Result<IReadOnlyList<ActiveAlertWorklistItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:alerts:read";
}
