using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.CreateCompensationChangeRequest;

public sealed record CreateCompensationChangeRequestCommand(
    Guid EmployeeId,
    CompensationChangeType ChangeType,
    decimal ProposedSalary,
    DateOnly EffectiveDate,
    string? Justification,
    decimal? PerformanceScore,
    decimal? DepartmentBudgetAmount) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:compensation:write";
}
