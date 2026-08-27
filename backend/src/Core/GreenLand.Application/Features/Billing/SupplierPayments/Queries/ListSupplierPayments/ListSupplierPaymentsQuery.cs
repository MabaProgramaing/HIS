using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SupplierPayments.DTOs;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Queries.ListSupplierPayments;

public sealed record ListSupplierPaymentsQuery(Guid? SupplierId = null) : IQuery<Result<IReadOnlyList<SupplierPaymentDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:supplier-payments:read";
}
