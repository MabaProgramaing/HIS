using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.ApproveInsuranceEnrollment;

public sealed record ApproveInsuranceEnrollmentCommand(Guid Id, Guid ApproverId, string? CardNumber)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:insurance:write";
}
