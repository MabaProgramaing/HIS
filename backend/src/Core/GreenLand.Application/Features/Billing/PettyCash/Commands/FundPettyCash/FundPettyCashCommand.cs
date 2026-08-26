using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.FundPettyCash;

/// <summary>Puts cash into a petty cash fund -- the initial float, or a top-up outside the normal
/// Replenishment cycle (spec §29 Initial Fund). Posts Dr the fund's own GL account, Cr the
/// caller-chosen source account.</summary>
public sealed record FundPettyCashCommand(
    Guid FundId,
    Guid FiscalPeriodId,
    DateOnly TransactionDate,
    decimal Amount,
    Guid SourceAccountId,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:petty-cash:write";
}
