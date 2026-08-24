using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.RevokeCredential;

public sealed record RevokeCredentialCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:write";
}
