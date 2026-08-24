using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Commands.SetWorkforceEstablishmentActive;

public sealed record SetWorkforceEstablishmentActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-establishments:write";
}
