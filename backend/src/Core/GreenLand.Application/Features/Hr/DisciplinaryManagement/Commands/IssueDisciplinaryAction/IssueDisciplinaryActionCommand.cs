using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.IssueDisciplinaryAction;

public sealed record IssueDisciplinaryActionCommand(Guid ActionId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:disciplinary:write";
}
