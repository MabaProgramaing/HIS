using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.CancelBenefitEnrollment;

public sealed record CancelBenefitEnrollmentCommand(Guid Id, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:write";
}
