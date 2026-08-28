using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.RecordDisciplinaryDecision;

public sealed record RecordDisciplinaryDecisionCommand(Guid CaseId, string DecisionSummary, DateOnly DecisionDate)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryCase";

    public string? EntityId => CaseId.ToString();
}
