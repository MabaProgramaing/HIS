using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ApproveDisciplinaryActionByHr;

public sealed record ApproveDisciplinaryActionByHrCommand(Guid ActionId, string ApprovedBy) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryAction";

    public string? EntityId => ActionId.ToString();
}
