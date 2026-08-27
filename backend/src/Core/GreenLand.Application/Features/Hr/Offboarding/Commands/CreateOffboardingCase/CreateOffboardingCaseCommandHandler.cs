using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CreateOffboardingCase;

public sealed class CreateOffboardingCaseCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateOffboardingCaseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOffboardingCaseCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.Validation("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (employee.EmploymentStatus == EmploymentStatus.Terminated)
            return Result.Failure<Guid>(Error.Conflict("Employee.AlreadyTerminated", "This employee is already terminated."));

        var hasOpenCase = await dbContext.OffboardingCases.AsNoTracking()
            .AnyAsync(c => c.EmployeeId == request.EmployeeId && c.Status != OffboardingCaseStatus.Closed, cancellationToken);

        if (hasOpenCase)
            return Result.Failure<Guid>(Error.Conflict("OffboardingCase.AlreadyOpen", "This employee already has an open offboarding case."));

        var offboardingCase = OffboardingCase.Create(
            request.EmployeeId, request.TerminationReason, request.NoticeDate, request.LastWorkingDate, request.InitiatedBy);

        await unitOfWork.Repository<OffboardingCase>().AddAsync(offboardingCase, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(offboardingCase.Id);
    }
}
