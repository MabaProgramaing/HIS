using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.CreateDisciplinaryCase;

public sealed record CreateDisciplinaryCaseCommand(
    Guid EmployeeId,
    string ReportedBy,
    DateOnly IncidentDate,
    string Description,
    DisciplinarySeverity Severity) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryCase";
}
