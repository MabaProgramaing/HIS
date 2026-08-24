using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.LeavePolicies.Commands.UpdateLeavePolicy;

public sealed record UpdateLeavePolicyCommand(
    Guid Id,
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
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:leave-policies:write";
}
