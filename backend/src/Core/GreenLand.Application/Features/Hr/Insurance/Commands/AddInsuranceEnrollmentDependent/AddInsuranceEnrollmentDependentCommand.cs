using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.AddInsuranceEnrollmentDependent;

public sealed record AddInsuranceEnrollmentDependentCommand(Guid InsuranceEnrollmentId, Guid DependentId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
