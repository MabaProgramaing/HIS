using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomerPayments.DTOs;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Queries.ListCustomerPayments;

public sealed record ListCustomerPaymentsQuery(Guid? CustomerId = null) : IQuery<Result<IReadOnlyList<CustomerPaymentDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:customer-payments:read";
}
