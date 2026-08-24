using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.TerminateInsuranceEnrollment;

public sealed record TerminateInsuranceEnrollmentCommand(Guid Id, DateOnly EndDate, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
