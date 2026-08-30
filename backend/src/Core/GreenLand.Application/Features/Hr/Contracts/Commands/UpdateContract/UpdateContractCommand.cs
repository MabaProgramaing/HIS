using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.UpdateContract;

public sealed record UpdateContractCommand(
    Guid Id,
    ContractType ContractType,
    DateOnly StartDate,
    DateOnly? EndDate,
    int? ProbationMonths,
    int? NoticePeriodDays,
    decimal? BaseSalary,
    decimal? AllowancesTotal,
    decimal? WorkHoursPerWeek,
    string? Clauses,
    string? Currency) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:write";
}
