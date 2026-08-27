using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Accounts.Commands.ReclassifyAccountCashFlow;

/// <summary>Retags an existing account's Cash Flow Statement classification (spec §6) after the
/// fact -- a chart of accounts is usually built before anyone thinks about cash flow reporting, so
/// accounts created before <see cref="Account.IsCashAccount"/>/<see cref="Account.CashFlowCategory"/>
/// existed need a way to be classified without recreating them.</summary>
public sealed record ReclassifyAccountCashFlowCommand(Guid Id, bool IsCashAccount, CashFlowCategory? CashFlowCategory)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:accounts:write";
}
