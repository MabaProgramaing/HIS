using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.CloseDisciplinaryCase;

public sealed record CloseDisciplinaryCaseCommand(Guid CaseId, string? ClosureNotes) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryCase";

    public string? EntityId => CaseId.ToString();
}
