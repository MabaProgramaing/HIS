using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Accruals.Commands.CreateAccrual;

/// <summary>Recognizes an Expense or Revenue amount before the real invoice arrives (spec §118).
/// Posts its own Journal Entry immediately -- recording the accrual is itself the source financial
/// event, the same as a Bank Deposit or Depreciation run.</summary>
public sealed record CreateAccrualCommand(
    AccrualType Type,
    Guid AccrualAccountId,
    Guid RecognitionAccountId,
    decimal Amount,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description,
    Guid? CompanyId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:accruals:write";
}
