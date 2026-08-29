using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax.DTOs;

namespace GreenLand.Application.Features.Billing.Tax.Queries.ListTaxCodes;

public sealed record ListTaxCodesQuery(bool IncludeInactive) : IQuery<Result<IReadOnlyList<TaxCodeDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:tax-codes:read";
}
