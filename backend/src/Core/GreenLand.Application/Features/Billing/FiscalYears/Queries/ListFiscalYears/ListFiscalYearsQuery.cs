using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FiscalYears.DTOs;

namespace GreenLand.Application.Features.Billing.FiscalYears.Queries.ListFiscalYears;

public sealed record ListFiscalYearsQuery : IQuery<Result<IReadOnlyList<FiscalYearDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-years:read";
}
