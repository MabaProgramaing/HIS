using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.StartCredentialVerification;

public sealed record StartCredentialVerificationCommand(Guid CredentialVerificationId, string? Method, string? Source) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:write";
}
