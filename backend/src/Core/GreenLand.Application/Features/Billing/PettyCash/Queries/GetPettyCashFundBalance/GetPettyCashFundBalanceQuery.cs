using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PettyCash.Queries.GetPettyCashFundBalance;

public sealed record GetPettyCashFundBalanceQuery(Guid FundId) : IQuery<Result<decimal>>, IRequirePermission
{
    public string PermissionCode => "billing:petty-cash:read";
}
