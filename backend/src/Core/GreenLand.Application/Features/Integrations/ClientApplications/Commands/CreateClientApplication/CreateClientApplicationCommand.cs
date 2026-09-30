using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.CreateClientApplication;

public sealed record CreateClientApplicationCommand(string Name, string? Description, IReadOnlyList<string> Scopes)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:write";
}
