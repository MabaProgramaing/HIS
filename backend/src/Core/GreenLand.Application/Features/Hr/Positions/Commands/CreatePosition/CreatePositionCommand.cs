using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Positions.Commands.CreatePosition;

public sealed record CreatePositionCommand(
    string Code,
    Guid JobId,
    Guid FacilityId,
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
    bool IsBudgeted,
    DateOnly? EffectiveDate = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:positions:write";
}
