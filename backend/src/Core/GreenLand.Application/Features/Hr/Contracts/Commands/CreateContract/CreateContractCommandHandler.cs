using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.CreateContract;

public sealed class CreateContractCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateContractCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateContractCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("Contract.InvalidEmployee", "The specified employee does not exist."));

        var positionExists = await dbContext.Positions.AsNoTracking().AnyAsync(p => p.Id == request.PositionId, cancellationToken);

        if (!positionExists)
            return Result.Failure<Guid>(Error.Validation("Contract.InvalidPosition", "The specified position does not exist."));

        var repository = unitOfWork.Repository<EmploymentContract>();

        var number = request.ContractNumber.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new ContractByNumberSpec(number), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Contract.NumberTaken", $"Contract number '{number}' is already in use."));

        var contract = EmploymentContract.Create(
            request.ContractNumber,
            request.EmployeeId,
            request.PositionId,
            request.ContractType,
            request.StartDate,
            request.EndDate,
            request.ProbationMonths,
            request.NoticePeriodDays,
            request.BaseSalary,
            request.AllowancesTotal,
            request.WorkHoursPerWeek,
            request.Clauses,
            salaryStepId: request.SalaryStepId,
            currency: request.Currency);

        await repository.AddAsync(contract, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(contract.Id);
    }
}
