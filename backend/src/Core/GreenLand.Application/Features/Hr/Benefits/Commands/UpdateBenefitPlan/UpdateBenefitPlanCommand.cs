using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.UpdateBenefitPlan;

public sealed record UpdateBenefitPlanCommand(Guid Id, string Name, decimal EmployerCost, decimal EmployeeCost, string? Description, bool AllowsDependents)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:write";
}
