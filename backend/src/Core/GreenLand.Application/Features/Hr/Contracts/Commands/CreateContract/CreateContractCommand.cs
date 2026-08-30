using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.CreateContract;

public sealed record CreateContractCommand(
    string ContractNumber,
    Guid EmployeeId,
    Guid PositionId,
    ContractType ContractType,
    DateOnly StartDate,
    DateOnly? EndDate,
    int? ProbationMonths,
    int? NoticePeriodDays,
    decimal? BaseSalary,
    decimal? AllowancesTotal,
    decimal? WorkHoursPerWeek,
    string? Clauses,
    Guid? SalaryStepId = null,
    string? Currency = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:write";
}
