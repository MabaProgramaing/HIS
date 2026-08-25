using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.CreatePlan;

public sealed record CreatePlanCommand(
    Guid EmployeeId,
    Guid ManagerId,
    string Issue,
    string ExpectedImprovement,
    string? SupportProvided,
    DateOnly StartDate,
    DateOnly EndDate,
    Guid? HrRepresentativeId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-improvement-plans:write";
}
