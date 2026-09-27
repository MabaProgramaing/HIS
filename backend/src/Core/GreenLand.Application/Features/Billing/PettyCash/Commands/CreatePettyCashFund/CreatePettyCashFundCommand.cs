using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.CreatePettyCashFund;

public sealed record CreatePettyCashFundCommand(string Code, string Name, string CustodianName, Guid FundAccountId, decimal ImprestAmount, Guid? CompanyId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:petty-cash:write";
}
