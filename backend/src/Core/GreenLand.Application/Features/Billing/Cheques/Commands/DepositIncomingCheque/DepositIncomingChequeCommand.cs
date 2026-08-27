using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.DepositIncomingCheque;

/// <summary>Deposits a previously-recorded incoming cheque -- the point it actually reaches the GL
/// (spec §33 Deposited). Posts Dr the bank account's GL account, Cr the cheque's own offset account.</summary>
public sealed record DepositIncomingChequeCommand(Guid ChequeId, Guid FiscalPeriodId, DateOnly DepositDate)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:cheques:write";
}
