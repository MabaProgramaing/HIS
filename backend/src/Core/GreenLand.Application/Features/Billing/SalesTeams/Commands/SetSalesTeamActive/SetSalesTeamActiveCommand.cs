using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesTeams.Commands.SetSalesTeamActive;

public sealed record SetSalesTeamActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-teams:write";
}
