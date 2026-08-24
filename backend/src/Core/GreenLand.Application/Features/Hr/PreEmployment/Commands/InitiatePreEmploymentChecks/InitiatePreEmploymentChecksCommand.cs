using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PreEmployment.Commands.InitiatePreEmploymentChecks;

public sealed record InitiatePreEmploymentChecksCommand(Guid ApplicationId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:preemployment:write";
}
