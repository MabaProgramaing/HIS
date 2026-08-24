using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Positions.Commands.UpdatePosition;

public sealed record UpdatePositionCommand(
    Guid Id,
    Guid JobId,
    Guid OrgUnitId,
    PositionEmploymentType EmploymentType,
    Guid? CostCenterId,
    Guid? JobGradeId,
    decimal Fte,
    decimal? BudgetedSalary,
    Guid? ReportingPositionId,
    Guid? FunctionalManagerPositionId,
    bool IsTemporary,
    bool IsActingRole,
    bool IsBudgeted) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:positions:write";
}
