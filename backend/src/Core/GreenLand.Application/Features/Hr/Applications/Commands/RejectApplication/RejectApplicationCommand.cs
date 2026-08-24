using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Applications.Commands.RejectApplication;

public sealed record RejectApplicationCommand(Guid ApplicationId, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:applications:write";
}
