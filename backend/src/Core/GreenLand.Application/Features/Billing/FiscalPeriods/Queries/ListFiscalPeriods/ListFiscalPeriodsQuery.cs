using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FiscalPeriods.DTOs;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.Queries.ListFiscalPeriods;

public sealed record ListFiscalPeriodsQuery(Guid FiscalYearId) : IQuery<Result<IReadOnlyList<FiscalPeriodDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-periods:read";
}
