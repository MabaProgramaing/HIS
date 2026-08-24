using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsurancePlan;

public sealed record CreateInsurancePlanCommand(
    Guid InsuranceProviderId, string Code, string Name, InsuranceCoverageType CoverageType,
    decimal DefaultEmployeeContribution, decimal DefaultEmployerContribution, string? CoverageDetails)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
