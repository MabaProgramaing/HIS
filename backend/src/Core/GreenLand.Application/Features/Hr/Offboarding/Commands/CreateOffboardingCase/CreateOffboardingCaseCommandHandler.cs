using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CreateOffboardingCase;

/// <summary>Also moves the employee to <see cref="EmploymentStatus.NoticePeriod"/> (P1 gap-analysis
/// finding) when opening the case doesn't already reflect a more specific status -- a suspended or
/// on-leave employee serving notice keeps that status, since notice-period is a weaker signal than
/// either.</summary>
public sealed class CreateOffboardingCaseCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateOffboardingCaseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOffboardingCaseCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.Validation("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (employee.EmploymentStatus is EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased)
            return Result.Failure<Guid>(Error.Conflict("Employee.AlreadyTerminated", "This employee has already left the organization."));

        var hasOpenCase = await dbContext.OffboardingCases.AsNoTracking()
            .AnyAsync(c => c.EmployeeId == request.EmployeeId && c.Status != OffboardingCaseStatus.Closed, cancellationToken);

        if (hasOpenCase)
            return Result.Failure<Guid>(Error.Conflict("OffboardingCase.AlreadyOpen", "This employee already has an open offboarding case."));

        var offboardingCase = OffboardingCase.Create(
            request.EmployeeId, request.TerminationReason, request.NoticeDate, request.LastWorkingDate, request.InitiatedBy);

        await unitOfWork.Repository<OffboardingCase>().AddAsync(offboardingCase, cancellationToken);

        // Only from the plain Active status -- a Suspended or OnLeave employee serving notice keeps that
        // more specific status; NoticePeriod would be a weaker, less informative signal to overwrite it with.
        if (employee.EmploymentStatus == EmploymentStatus.Active)
        {
            employee.ChangeStatus(EmploymentStatus.NoticePeriod);
            unitOfWork.Repository<Employee>().Update(employee);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(offboardingCase.Id);
    }
}
