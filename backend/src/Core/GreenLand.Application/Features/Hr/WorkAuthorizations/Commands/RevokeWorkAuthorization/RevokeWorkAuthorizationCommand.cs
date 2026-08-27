using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Commands.RevokeWorkAuthorization;

public sealed record RevokeWorkAuthorizationCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:work-authorizations:write";
}
