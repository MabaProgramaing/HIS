using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierAdvance;

/// <summary>Mirrors <c>RecordCustomerAdvanceCommand</c> for the AP side (spec §14 Supplier Advances).</summary>
public sealed record RecordSupplierAdvanceCommand(
    Guid SupplierId,
    Guid FiscalPeriodId,
    DateOnly PaymentDate,
    Guid CashAccountId,
    Guid AdvanceAccountId,
    decimal Amount,
    string? Description,
    string? PaymentReference = null,
    Guid? CompanyId = null,
    Guid? BranchId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:supplier-payments:write";
}
