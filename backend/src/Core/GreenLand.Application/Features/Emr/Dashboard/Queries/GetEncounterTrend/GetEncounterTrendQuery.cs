using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Dashboard.DTOs;

namespace GreenLand.Application.Features.Emr.Dashboard.Queries.GetEncounterTrend;

public sealed record GetEncounterTrendQuery(int DaysBack) : IQuery<Result<EncounterTrendDto>>, IRequirePermission
{
    public string PermissionCode => "emr:dashboard:read";
}
