using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Oppe.Commands.CreateOppeEvaluation;

public sealed record CreateOppeEvaluationCommand(Guid EmployeeId, DateOnly PeriodStart, DateOnly PeriodEnd, string? MetricsSummary, string? Notes)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:oppe:write";
}
