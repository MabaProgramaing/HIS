using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.StartDisciplinaryInvestigation;

public sealed record StartDisciplinaryInvestigationCommand(Guid CaseId, Guid InvestigatorId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryCase";

    public string? EntityId => CaseId.ToString();
}
