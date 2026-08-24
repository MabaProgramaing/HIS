using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Oppe.Commands.UpdateOppeMetrics;

public sealed record UpdateOppeMetricsCommand(Guid Id, string? MetricsSummary, string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:oppe:write";
}
