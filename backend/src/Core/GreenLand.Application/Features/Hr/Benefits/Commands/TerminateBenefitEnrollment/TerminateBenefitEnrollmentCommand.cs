using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.TerminateBenefitEnrollment;

public sealed record TerminateBenefitEnrollmentCommand(Guid Id, DateOnly EffectiveTo, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:write";
}
