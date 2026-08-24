using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.EnrollBenefit;

public sealed class EnrollBenefitCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<EnrollBenefitCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EnrollBenefitCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var plan = await unitOfWork.Repository<BenefitPlan>().GetByIdAsync(request.BenefitPlanId, cancellationToken);

        if (plan is null)
            return Result.Failure<Guid>(Error.NotFound("BenefitPlan.NotFound", $"Benefit plan '{request.BenefitPlanId}' was not found."));

        if (!plan.IsActive)
            return Result.Failure<Guid>(Error.Conflict("BenefitPlan.Inactive", "This benefit plan is not active."));

        if (request.DependentId is not null)
        {
            if (!plan.AllowsDependents)
                return Result.Failure<Guid>(Error.Validation("BenefitPlan.DependentsNotAllowed", "This benefit plan does not allow dependent enrollment."));

            var dependent = await unitOfWork.Repository<EmployeeDependent>().GetByIdAsync(request.DependentId.Value, cancellationToken);

            if (dependent is null || dependent.EmployeeId != request.EmployeeId)
                return Result.Failure<Guid>(Error.Validation("EmployeeDependent.Invalid", "The specified dependent does not belong to this employee."));
        }

        var alreadyEnrolled = await dbContext.BenefitEnrollments.AsNoTracking()
            .AnyAsync(e => e.EmployeeId == request.EmployeeId && e.BenefitPlanId == request.BenefitPlanId
                && e.DependentId == request.DependentId && e.Status == BenefitEnrollmentStatus.Active, cancellationToken);

        if (alreadyEnrolled)
            return Result.Failure<Guid>(Error.Conflict("BenefitEnrollment.AlreadyEnrolled", "There is already an active enrollment for this employee/plan/dependent combination."));

        var enrollment = BenefitEnrollment.Create(
            request.EmployeeId, request.BenefitPlanId, request.DependentId, request.EffectiveFrom, request.EmployerCostOverride, request.EmployeeCostOverride);

        await unitOfWork.Repository<BenefitEnrollment>().AddAsync(enrollment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(enrollment.Id);
    }
}
