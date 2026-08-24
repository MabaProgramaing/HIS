using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.SubmitCredentialForVerification;

public sealed record SubmitCredentialForVerificationCommand(Guid Id) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:write";
}
