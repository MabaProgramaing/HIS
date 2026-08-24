using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.MarkCredentialExpired;

public sealed record MarkCredentialExpiredCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:write";
}
