using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.RecordIncomingCheque;

/// <summary>Records receipt of a cheque from a customer/other payer -- deliberately posts no Journal
/// Entry yet (spec §33). A cheque sitting in hand isn't income until it's actually deposited into
/// the bank; see <c>DepositIncomingChequeCommand</c>.</summary>
public sealed record RecordIncomingChequeCommand(
    string ChequeNumber,
    Guid BankAccountId,
    string PayerName,
    decimal Amount,
    DateOnly ReceivedDate,
    DateOnly? DueDate,
    Guid OffsetAccountId,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:cheques:write";
}
