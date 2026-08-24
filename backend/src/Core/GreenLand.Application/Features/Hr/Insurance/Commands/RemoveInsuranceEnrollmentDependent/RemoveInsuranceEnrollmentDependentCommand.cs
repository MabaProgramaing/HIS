using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.RemoveInsuranceEnrollmentDependent;

public sealed record RemoveInsuranceEnrollmentDependentCommand(Guid InsuranceEnrollmentId, Guid DependentId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
