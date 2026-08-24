using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.EnrollBenefit;

public sealed record EnrollBenefitCommand(
    Guid EmployeeId, Guid BenefitPlanId, Guid? DependentId, DateOnly EffectiveFrom, decimal? EmployerCostOverride, decimal? EmployeeCostOverride)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:write";
}
