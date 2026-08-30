using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeavePolicies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeavePolicies.Queries.ListLeavePolicies;

public sealed class ListLeavePoliciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLeavePoliciesQuery, Result<IReadOnlyList<LeavePolicyDto>>>
{
    public async Task<Result<IReadOnlyList<LeavePolicyDto>>> Handle(ListLeavePoliciesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LeavePolicies.AsNoTracking();

        if (request.LeaveTypeId is not null)
            query = query.Where(p => p.LeaveTypeId == request.LeaveTypeId);

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        var joined =
            from p in query
            join lt in dbContext.LeaveTypes.AsNoTracking() on p.LeaveTypeId equals lt.Id
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            orderby lt.Name, p.FacilityId, p.EffectiveFrom descending
            select new LeavePolicyDto(
                p.Id, p.LeaveTypeId, lt.Name, p.EffectiveFrom, p.FacilityId, f == null ? null : f.Name,
                p.EmployeeType == null ? null : p.EmployeeType.ToString(), p.Gender == null ? null : p.Gender.ToString(),
                p.MinJobGradeLevel, p.AnnualEntitlementDays, p.AccrualFrequency.ToString(), p.AccrualAmountPerPeriod,
                p.RequiresProbationComplete, p.MinServiceMonths, p.MinRequestDays, p.MaxRequestDays,
                p.CarryForwardAllowed, p.CarryForwardMaxDays, p.ExpiryMonthsAfterYearEnd, p.RequiresAttachmentAboveDays,
                p.RequiresHrApproval, p.AllowEncashment, p.MaxEncashmentDaysPerYear, p.AllowNegativeBalance,
                p.MaxNegativeBalanceDays, p.IsActive);

        var policies = await joined.ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<LeavePolicyDto>>(policies);
    }
}
