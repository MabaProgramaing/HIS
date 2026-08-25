using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PromotionsTransfers.DTOs;

namespace GreenLand.Application.Features.Hr.PromotionsTransfers.Commands.PromoteEmployee;

/// <summary>
/// Spec §77's workflow (Manager Proposal → Eligibility Validation → HR Review → Compensation Review →
/// Budget Validation → Approval → Effective Date) mapped onto this codebase's existing mechanisms rather
/// than a new promotion-approval entity: calling this command IS the "Manager Proposal" and its own
/// "Eligibility Validation" (the new position's job grade must be strictly higher than the current one);
/// the position/grade change it performs is immediate (matching <c>TransferEmployeeCommand</c>'s own no-
/// approval precedent), while "HR Review → Compensation Review → Budget Validation → Approval" is Phase
/// 9's existing <c>CompensationChangeRequest</c> HR-then-Finance chain, reused verbatim for the optional
/// salary increase (<see cref="ProposedSalary"/>) -- see <c>PromoteEmployeeCommandHandler</c>.
/// </summary>
public sealed record PromoteEmployeeCommand(
    Guid EmployeeId,
    Guid NewPositionId,
    Guid? NewManagerId,
    DateOnly EffectiveDate,
    string? Reason,
    decimal? ProposedSalary,
    string? Justification,
    decimal? DepartmentBudgetAmount) : ICommand<Result<PromoteEmployeeResultDto>>, IRequirePermission
{
    public string PermissionCode => "hr:promotions:write";
}
