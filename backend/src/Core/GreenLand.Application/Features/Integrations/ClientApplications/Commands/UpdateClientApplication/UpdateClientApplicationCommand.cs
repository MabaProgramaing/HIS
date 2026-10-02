using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.UpdateClientApplication;

public sealed record UpdateClientApplicationCommand(Guid Id, string? Description, IReadOnlyList<string> Scopes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:write";
}
