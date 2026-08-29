using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.CreateRecordRetentionPolicy;

public sealed record CreateRecordRetentionPolicyCommand(
    RecordRetentionCategory Category, Guid? FacilityId, DateOnly EffectiveFrom, int RetentionYears)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:record-retention-policies:write";
}
