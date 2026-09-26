using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.LeavePolicies.Commands.ReviseLeavePolicy;

/// <summary>Replaces the old in-place <c>UpdateLeavePolicyCommand</c> (P1 gap-analysis finding: policy
/// edits were never actually prospective-only despite the entity's own doc comment claiming it). Creates a
/// brand-new <see cref="LeavePolicy"/> row effective from <see cref="EffectiveFrom"/> rather than mutating
/// <see cref="PreviousPolicyId"/> -- that row, and every already-posted <see cref="LeaveLedgerEntry"/> that
/// used it, is left untouched.</summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record ReviseLeavePolicyCommand(
    Guid PreviousPolicyId,
    DateOnly EffectiveFrom,
    Guid? FacilityId,
    EmployeeType? EmployeeType,
    Gender? Gender,
    int? MinJobGradeLevel,
    decimal AnnualEntitlementDays,
    AccrualFrequency AccrualFrequency,
    decimal AccrualAmountPerPeriod,
    bool RequiresProbationComplete,
    int? MinServiceMonths,
    decimal? MinRequestDays,
    decimal? MaxRequestDays,
    bool CarryForwardAllowed,
    decimal? CarryForwardMaxDays,
    int? ExpiryMonthsAfterYearEnd,
    decimal? RequiresAttachmentAboveDays,
    bool RequiresHrApproval,
    bool AllowEncashment,
    decimal? MaxEncashmentDaysPerYear,
    bool AllowNegativeBalance,
    decimal? MaxNegativeBalanceDays)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-policies:write";
}
