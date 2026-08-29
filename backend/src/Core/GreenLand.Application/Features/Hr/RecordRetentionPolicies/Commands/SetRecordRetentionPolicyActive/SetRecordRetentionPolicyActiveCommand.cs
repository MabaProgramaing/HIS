using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.SetRecordRetentionPolicyActive;

public sealed record SetRecordRetentionPolicyActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:record-retention-policies:write";
}
