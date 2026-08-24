using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PreEmployment.Commands.RecordPreEmploymentCheckResult;

public sealed record RecordPreEmploymentCheckResultCommand(Guid Id, PreEmploymentCheckStatus Status, Guid? VerifiedByEmployeeId, string? Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:preemployment:write";
}
