using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomerPayments.DTOs;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Queries.ListCustomerPayments;

/// <summary>BranchId/CompanyId are forced to the caller's own assigned data scope where a restriction
/// applies (spec §60), regardless of what is asked for here.</summary>
public sealed record ListCustomerPaymentsQuery(Guid? CustomerId = null)
    : IQuery<Result<IReadOnlyList<CustomerPaymentDto>>>, IRequirePermission, IBranchScopedQuery, ICompanyScopedQuery
{
    public string PermissionCode => "billing:customer-payments:read";

    public Guid? BranchId { get; set; }

    public Guid? CompanyId { get; set; }
}
