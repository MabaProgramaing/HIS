using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CalculateFinalSettlement;

/// <summary>
/// Computes the Final Settlement (spec §99) and creates the real "Final Payroll" step -- a
/// <see cref="GreenLand.Domain.Entities.Hr.PayrollRun"/> of <see cref="GreenLand.Domain.Entities.Hr.PayrollRunType.FinalSettlement"/>
/// seeded with the calculated amounts as ordinary <see cref="GreenLand.Domain.Entities.Hr.PayslipLine"/> rows
/// -- reusing the exact mechanism spec §8's payroll engine already provides rather than inventing a parallel
/// one. Returns the run's id; HR drives it through its own ordinary Draft-through-Posted lifecycle from
/// there via the existing PayrollRuns commands/controller.
/// </summary>
public sealed record CalculateFinalSettlementCommand(Guid CaseId) : ICommand<Result<FinalSettlementResultDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "OffboardingCase";

    public string? EntityId => CaseId.ToString();
}
