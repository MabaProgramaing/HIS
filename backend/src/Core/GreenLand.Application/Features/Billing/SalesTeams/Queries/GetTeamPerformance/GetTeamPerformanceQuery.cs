using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesTeams.DTOs;

namespace GreenLand.Application.Features.Billing.SalesTeams.Queries.GetTeamPerformance;

public sealed record GetTeamPerformanceQuery(Guid SalesTeamId, Guid FiscalPeriodId) : IQuery<Result<TeamPerformanceDto>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-teams:read";
}
