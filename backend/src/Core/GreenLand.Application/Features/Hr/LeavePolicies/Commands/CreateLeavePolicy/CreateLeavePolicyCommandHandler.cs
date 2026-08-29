using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeavePolicies.Commands.CreateLeavePolicy;

public sealed class CreateLeavePolicyCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateLeavePolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateLeavePolicyCommand request, CancellationToken cancellationToken)
    {
        var leaveType = await unitOfWork.Repository<LeaveType>().GetByIdAsync(request.LeaveTypeId, cancellationToken);

        if (leaveType is null)
            return Result.Failure<Guid>(Error.NotFound("LeaveType.NotFound", $"Leave type '{request.LeaveTypeId}' was not found."));

        if (request.FacilityId is not null && await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        var policy = LeavePolicy.Create(
            request.LeaveTypeId, request.EffectiveFrom, request.FacilityId, request.EmployeeType, request.Gender, request.MinJobGradeLevel,
            request.AnnualEntitlementDays, request.AccrualFrequency, request.AccrualAmountPerPeriod,
            request.RequiresProbationComplete, request.MinServiceMonths, request.MinRequestDays, request.MaxRequestDays,
            request.CarryForwardAllowed, request.CarryForwardMaxDays, request.ExpiryMonthsAfterYearEnd,
            request.RequiresAttachmentAboveDays, request.RequiresHrApproval, request.AllowEncashment,
            request.MaxEncashmentDaysPerYear, request.AllowNegativeBalance, request.MaxNegativeBalanceDays);

        await unitOfWork.Repository<LeavePolicy>().AddAsync(policy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(policy.Id);
    }
}
