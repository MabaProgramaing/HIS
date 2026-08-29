using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ResolveDisciplinaryActionAppeal;

public sealed record ResolveDisciplinaryActionAppealCommand(Guid ActionId, DisciplinaryAppealOutcome Outcome, string? Notes)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryAction";

    public string? EntityId => ActionId.ToString();
}
