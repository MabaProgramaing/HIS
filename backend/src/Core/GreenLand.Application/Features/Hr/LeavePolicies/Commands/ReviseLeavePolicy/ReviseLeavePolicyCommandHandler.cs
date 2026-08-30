using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeavePolicies.Commands.ReviseLeavePolicy;

public sealed class ReviseLeavePolicyCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReviseLeavePolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReviseLeavePolicyCommand request, CancellationToken cancellationToken)
    {
        var previousPolicy = await unitOfWork.Repository<LeavePolicy>().GetByIdAsync(request.PreviousPolicyId, cancellationToken);

        if (previousPolicy is null)
            return Result.Failure<Guid>(Error.NotFound("LeavePolicy.NotFound", $"Leave policy '{request.PreviousPolicyId}' was not found."));

        if (request.EffectiveFrom < DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date))
            return Result.Failure<Guid>(Error.Validation("LeavePolicy.EffectiveDateMustBeProspective", "A revised policy's effective date cannot be in the past."));

        if (request.FacilityId is not null && await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        var revision = LeavePolicy.Create(
            previousPolicy.LeaveTypeId, request.EffectiveFrom, request.FacilityId, request.EmployeeType, request.Gender, request.MinJobGradeLevel,
            request.AnnualEntitlementDays, request.AccrualFrequency, request.AccrualAmountPerPeriod,
            request.RequiresProbationComplete, request.MinServiceMonths, request.MinRequestDays, request.MaxRequestDays,
            request.CarryForwardAllowed, request.CarryForwardMaxDays, request.ExpiryMonthsAfterYearEnd,
            request.RequiresAttachmentAboveDays, request.RequiresHrApproval, request.AllowEncashment,
            request.MaxEncashmentDaysPerYear, request.AllowNegativeBalance, request.MaxNegativeBalanceDays);

        await unitOfWork.Repository<LeavePolicy>().AddAsync(revision, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(revision.Id);
    }
}
