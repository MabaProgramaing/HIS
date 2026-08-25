using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.CreateSuccessionPlan;

public sealed record CreateSuccessionPlanCommand(
    Guid PositionId,
    Guid? CurrentHolderEmployeeId,
    RiskLevel RiskOfVacancy,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:succession-planning:write";
}
