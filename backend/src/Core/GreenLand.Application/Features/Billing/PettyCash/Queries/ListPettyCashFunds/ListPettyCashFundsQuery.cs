using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PettyCash.DTOs;

namespace GreenLand.Application.Features.Billing.PettyCash.Queries.ListPettyCashFunds;

public sealed record ListPettyCashFundsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<PettyCashFundDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:petty-cash:read";
}
