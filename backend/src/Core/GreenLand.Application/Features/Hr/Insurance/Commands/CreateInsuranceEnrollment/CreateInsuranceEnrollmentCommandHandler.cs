using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsuranceEnrollment;

public sealed class CreateInsuranceEnrollmentCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreateInsuranceEnrollmentCommand, Result<Guid>>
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
        var dependentRepository = unitOfWork.Repository<EmployeeDependent>();

        foreach (var dependentId in dependentIds)
        {
            var dependent = await dependentRepository.GetByIdAsync(dependentId, cancellationToken);

            if (dependent is null || dependent.EmployeeId != request.EmployeeId)
                return Result.Failure<Guid>(Error.Validation("EmployeeDependent.Invalid", $"Dependent '{dependentId}' does not belong to this employee."));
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
