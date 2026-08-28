using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ScheduleDisciplinaryHearing;

public sealed record ScheduleDisciplinaryHearingCommand(Guid CaseId, DateOnly HearingDate, string? HearingNotes)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryCase";

    public string? EntityId => CaseId.ToString();
}
