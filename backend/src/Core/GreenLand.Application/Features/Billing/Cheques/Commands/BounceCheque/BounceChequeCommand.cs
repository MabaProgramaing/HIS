using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.BounceCheque;

/// <summary>The cheque failed at the bank after it had already posted -- insufficient funds on an
/// outgoing cheque, or a deposited incoming one returned unpaid. Reverses the original Journal
/// Entry (debit/credit swapped).</summary>
public sealed record BounceChequeCommand(Guid ChequeId, Guid FiscalPeriodId, DateOnly BounceDate, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:cheques:write";
}
