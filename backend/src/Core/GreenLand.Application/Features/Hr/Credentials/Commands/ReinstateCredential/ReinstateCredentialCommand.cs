using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.ReinstateCredential;

public sealed record ReinstateCredentialCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:write";
}
