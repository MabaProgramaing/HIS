using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.ReviseContract;

/// <summary>
/// Drafts a new contract version against an existing one (Renewal/Amendment/Replacement, spec §19). The
/// prior contract keeps governing until the new draft is activated -- see
/// <c>ActivateContractCommandHandler</c>.
/// </summary>
public sealed record ReviseContractCommand(
    Guid ContractId,
    string NewContractNumber,
    ContractRevisionType RevisionType,
    ContractType ContractType,
    DateOnly StartDate,
    DateOnly? EndDate,
    int? ProbationMonths,
    int? NoticePeriodDays,
    decimal? BaseSalary,
    decimal? AllowancesTotal,
    decimal? WorkHoursPerWeek,
    string? Clauses,
    Guid? SalaryStepId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:write";
}
