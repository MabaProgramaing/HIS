using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AddDisciplinaryAction;

public sealed record AddDisciplinaryActionCommand(
    Guid CaseId,
    DisciplinaryActionType ActionType,
    string Description,
    DateOnly? SuspensionStartDate,
    DateOnly? SuspensionEndDate) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryAction";
}
