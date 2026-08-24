using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeavePolicies.Commands.UpdateLeavePolicy;

public sealed class UpdateLeavePolicyCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateLeavePolicyCommand, Result>
{
    public async Task<Result> Handle(UpdateLeavePolicyCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeavePolicy>();
        var policy = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (policy is null)
            return Result.Failure(Error.NotFound("LeavePolicy.NotFound", $"Leave policy '{request.Id}' was not found."));

        if (request.FacilityId is not null && await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is null)
            return Result.Failure(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        policy.Update(
            request.FacilityId, request.EmployeeType, request.Gender, request.MinJobGradeLevel,
            request.AnnualEntitlementDays, request.AccrualFrequency, request.AccrualAmountPerPeriod,
            request.RequiresProbationComplete, request.MinServiceMonths, request.MinRequestDays, request.MaxRequestDays,
            request.CarryForwardAllowed, request.CarryForwardMaxDays, request.ExpiryMonthsAfterYearEnd,
            request.RequiresAttachmentAboveDays, request.RequiresHrApproval, request.AllowEncashment,
            request.MaxEncashmentDaysPerYear, request.AllowNegativeBalance, request.MaxNegativeBalanceDays);

        repository.Update(policy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
