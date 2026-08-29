using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.ReviseRecordRetentionPolicy;

public sealed record ReviseRecordRetentionPolicyCommand(Guid PreviousPolicyId, DateOnly EffectiveFrom, int RetentionYears)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:record-retention-policies:write";
}
