using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesTeams.DTOs;

namespace GreenLand.Application.Features.Billing.SalesTeams.Queries.ListSalesTeams;

public sealed record ListSalesTeamsQuery(bool IncludeInactive) : IQuery<Result<IReadOnlyList<SalesTeamDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-teams:read";
}
