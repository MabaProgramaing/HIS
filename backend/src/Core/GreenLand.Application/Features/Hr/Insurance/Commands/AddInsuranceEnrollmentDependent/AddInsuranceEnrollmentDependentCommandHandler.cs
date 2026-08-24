using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.AddInsuranceEnrollmentDependent;

public sealed class AddInsuranceEnrollmentDependentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddInsuranceEnrollmentDependentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddInsuranceEnrollmentDependentCommand request, CancellationToken cancellationToken)
    {
        var enrollment = await unitOfWork.Repository<InsuranceEnrollment>().GetByIdAsync(request.InsuranceEnrollmentId, cancellationToken);

        if (enrollment is null)
            return Result.Failure<Guid>(Error.NotFound("InsuranceEnrollment.NotFound", $"Insurance enrollment '{request.InsuranceEnrollmentId}' was not found."));

        var dependent = await unitOfWork.Repository<EmployeeDependent>().GetByIdAsync(request.DependentId, cancellationToken);

        if (dependent is null || dependent.EmployeeId != enrollment.EmployeeId)
            return Result.Failure<Guid>(Error.Validation("EmployeeDependent.Invalid", "The specified dependent does not belong to this enrollment's employee."));

        var alreadyLinked = await dbContext.InsuranceEnrollmentDependents.AsNoTracking()
            .AnyAsync(d => d.InsuranceEnrollmentId == request.InsuranceEnrollmentId && d.EmployeeDependentId == request.DependentId, cancellationToken);

        if (alreadyLinked)
            return Result.Failure<Guid>(Error.Conflict("InsuranceEnrollmentDependent.AlreadyLinked", "This dependent is already linked to this enrollment."));

        var link = InsuranceEnrollmentDependent.Create(request.InsuranceEnrollmentId, request.DependentId);

        await unitOfWork.Repository<InsuranceEnrollmentDependent>().AddAsync(link, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(link.Id);
    }
}
