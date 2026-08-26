using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankReconciliations.DTOs;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Queries.GetBankReconciliation;

public sealed record GetBankReconciliationQuery(Guid BankReconciliationId) : IQuery<Result<BankReconciliationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:read";
}
