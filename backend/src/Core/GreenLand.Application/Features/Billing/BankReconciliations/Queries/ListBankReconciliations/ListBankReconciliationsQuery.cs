using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankReconciliations.DTOs;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Queries.ListBankReconciliations;

public sealed record ListBankReconciliationsQuery(Guid BankAccountId) : IQuery<Result<IReadOnlyList<BankReconciliationSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:read";
}
