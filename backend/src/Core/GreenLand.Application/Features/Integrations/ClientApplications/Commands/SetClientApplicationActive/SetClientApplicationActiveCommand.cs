using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationActive;

/// <summary>Deactivating an application stops every one of its keys working at once, without touching the keys.</summary>
public sealed record SetClientApplicationActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:write";
}
