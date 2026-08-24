using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsuranceEnrollment;

public sealed record CreateInsuranceEnrollmentCommand(
    Guid EmployeeId, Guid InsurancePlanId, DateOnly StartDate, decimal EmployeeContribution, decimal EmployerContribution, IReadOnlyList<Guid>? DependentIds)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
