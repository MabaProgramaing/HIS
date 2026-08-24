using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.CreateCompensationChangeRequest;

public sealed class CreateCompensationChangeRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateCompensationChangeRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var activeContract = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == request.EmployeeId && c.Status == ContractStatus.Active)
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeContract?.BaseSalary is null)
            return Result.Failure<Guid>(Error.Conflict("Contract.NoActiveSalary", "This employee has no active contract with a base salary to propose a change against."));

        if (request.ProposedSalary <= activeContract.BaseSalary.Value)
            return Result.Failure<Guid>(Error.Validation("CompensationChangeRequest.ProposedSalaryTooLow", "Proposed salary must be greater than the current salary."));

        var changeRequest = CompensationChangeRequest.Create(
            request.EmployeeId, request.ChangeType, activeContract.BaseSalary.Value, request.ProposedSalary,
            request.EffectiveDate, request.Justification, request.PerformanceScore, request.DepartmentBudgetAmount);

        await unitOfWork.Repository<CompensationChangeRequest>().AddAsync(changeRequest, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(changeRequest.Id);
    }
}
