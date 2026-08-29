using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.WaiveOffboardingClearance;

public sealed record WaiveOffboardingClearanceCommand(Guid ClearanceId, string WaivedBy, string Reason) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "OffboardingClearance";

    public string? EntityId => ClearanceId.ToString();
}
