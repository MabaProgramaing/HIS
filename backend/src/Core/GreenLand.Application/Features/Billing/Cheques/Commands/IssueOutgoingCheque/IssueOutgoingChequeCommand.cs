using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.IssueOutgoingCheque;

/// <summary>Writing and handing over an outgoing cheque is itself the payment event (spec §33) --
/// posts Dr the caller-chosen offset account (e.g. the payable it settles), Cr the bank account's
/// GL account, immediately.</summary>
public sealed record IssueOutgoingChequeCommand(
    string ChequeNumber,
    Guid BankAccountId,
    string PayeeName,
    decimal Amount,
    DateOnly IssueDate,
    DateOnly? DueDate,
    Guid FiscalPeriodId,
    Guid OffsetAccountId,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:cheques:write";
}
