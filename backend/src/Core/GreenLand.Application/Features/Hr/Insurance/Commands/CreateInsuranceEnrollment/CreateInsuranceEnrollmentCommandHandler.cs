using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsuranceEnrollment;

public sealed class CreateInsuranceEnrollmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext) : IRequestHandler<CreateInsuranceEnrollmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateInsuranceEnrollmentCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var plan = await unitOfWork.Repository<InsurancePlan>().GetByIdAsync(request.InsurancePlanId, cancellationToken);

        if (plan is null)
            return Result.Failure<Guid>(Error.NotFound("InsurancePlan.NotFound", $"Insurance plan '{request.InsurancePlanId}' was not found."));

        if (!plan.IsActive)
            return Result.Failure<Guid>(Error.Conflict("InsurancePlan.Inactive", "This insurance plan is not active."));

        var dependentIds = request.DependentIds ?? [];

        if (dependentIds.Count > 0)
        {
            // Load the named dependents in one query and confirm each both exists and belongs to
            // this employee (ownership check -- a caller must not attach another employee's
            // dependents to this enrollment).
            var ownedIdSet = await dbContext.EmployeeDependents.AsNoTracking()
                .Where(d => d.EmployeeId == request.EmployeeId && dependentIds.Contains(d.Id))
                .Select(d => d.Id)
                .ToHashSetAsync(cancellationToken);

            var invalidId = dependentIds.FirstOrDefault(id => !ownedIdSet.Contains(id));

            if (invalidId != Guid.Empty)
                return Result.Failure<Guid>(Error.Validation("EmployeeDependent.Invalid", $"Dependent '{invalidId}' does not belong to this employee."));
        }

        var enrollment = InsuranceEnrollment.Create(request.EmployeeId, request.InsurancePlanId, request.StartDate, request.EmployeeContribution, request.EmployerContribution);

        await unitOfWork.Repository<InsuranceEnrollment>().AddAsync(enrollment, cancellationToken);

        var linkRepository = unitOfWork.Repository<InsuranceEnrollmentDependent>();

        foreach (var dependentId in dependentIds)
        {
            var link = InsuranceEnrollmentDependent.Create(enrollment.Id, dependentId);
            await linkRepository.AddAsync(link, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(enrollment.Id);
    }
}
