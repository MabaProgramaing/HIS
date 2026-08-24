using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.FileDisciplinaryActionAppeal;

public sealed record FileDisciplinaryActionAppealCommand(Guid ActionId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:disciplinary:write";
}
