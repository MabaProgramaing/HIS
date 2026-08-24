using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.RejectDisciplinaryActionByHr;

public sealed record RejectDisciplinaryActionByHrCommand(Guid ActionId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:disciplinary:write";
}
