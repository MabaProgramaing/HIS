using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.CreateBenefitPlan;

public sealed record CreateBenefitPlanCommand(
    string Code, string Name, BenefitPlanType PlanType, decimal EmployerCost, decimal EmployeeCost, string? Description, bool AllowsDependents)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:write";
}
