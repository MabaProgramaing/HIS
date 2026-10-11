using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PrepaidSchedules.DTOs;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Queries.ListPrepaidSchedules;

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60).</summary>
public sealed record ListPrepaidSchedulesQuery : IQuery<Result<IReadOnlyList<PrepaidScheduleSummaryDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:prepaid-schedules:read";

    public Guid? CompanyId { get; set; }
}
