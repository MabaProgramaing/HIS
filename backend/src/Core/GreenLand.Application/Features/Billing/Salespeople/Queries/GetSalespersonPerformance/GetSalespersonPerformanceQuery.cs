using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.GetSalespersonPerformance;

public sealed record GetSalespersonPerformanceQuery(Guid SalespersonId, Guid FiscalPeriodId)
    : IQuery<Result<SalespersonPerformanceDto>>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:read";
}
