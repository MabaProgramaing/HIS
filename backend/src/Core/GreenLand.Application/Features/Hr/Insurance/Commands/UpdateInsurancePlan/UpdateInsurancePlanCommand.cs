using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.UpdateInsurancePlan;

public sealed record UpdateInsurancePlanCommand(Guid Id, string Name, decimal DefaultEmployeeContribution, decimal DefaultEmployerContribution, string? CoverageDetails)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
