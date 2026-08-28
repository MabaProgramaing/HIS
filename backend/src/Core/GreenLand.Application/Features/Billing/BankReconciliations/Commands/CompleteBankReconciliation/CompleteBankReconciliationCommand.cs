using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.CompleteBankReconciliation;

/// <summary>Marks a reconciliation session complete. Allowed even with unmatched lines still
/// outstanding -- see <see cref="GreenLand.Domain.Entities.Billing.BankReconciliation"/>'s own doc
/// comment for why this isn't blocked here.</summary>
public sealed record CompleteBankReconciliationCommand(Guid BankReconciliationId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:write";
}
