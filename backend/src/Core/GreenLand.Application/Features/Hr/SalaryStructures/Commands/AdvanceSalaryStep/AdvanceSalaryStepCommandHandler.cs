using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.AdvanceSalaryStep;

public sealed class AdvanceSalaryStepCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AdvanceSalaryStepCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AdvanceSalaryStepCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var contractRepository = unitOfWork.Repository<EmploymentContract>();

        var activeContract = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == request.EmployeeId && c.Status == ContractStatus.Active)
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeContract is null)
            return Result.Failure<Guid>(Error.Conflict("Contract.NoActiveContract", "This employee has no active contract to advance."));

        if (activeContract.SalaryStepId is null)
            return Result.Failure<Guid>(Error.Conflict(
                "EmploymentContract.NoSalaryStep", "This employee's current contract is not linked to a salary step; link one via a contract revision first."));

        var currentStep = await unitOfWork.Repository<SalaryStep>().GetByIdAsync(activeContract.SalaryStepId.Value, cancellationToken);

        if (currentStep is null)
            return Result.Failure<Guid>(Error.NotFound("SalaryStep.NotFound", $"Salary step '{activeContract.SalaryStepId}' was not found."));

        var nextStep = await dbContext.SalarySteps.AsNoTracking()
            .Where(s => s.SalaryBandId == currentStep.SalaryBandId && s.StepNumber == currentStep.StepNumber + 1 && s.IsActive)
            .FirstOrDefaultAsync(cancellationToken);

        if (nextStep is null)
            return Result.Failure<Guid>(Error.Conflict("SalaryStep.NoFurtherStep", "There is no further active salary step in this employee's band."));

        var newNumber = request.NewContractNumber.Trim().ToUpperInvariant();

        var numberTaken = await contractRepository.FirstOrDefaultAsync(new ContractByNumberSpec(newNumber), cancellationToken);

        if (numberTaken is not null)
            return Result.Failure<Guid>(Error.Conflict("Contract.NumberTaken", $"Contract number '{newNumber}' is already in use."));

        var newContract = EmploymentContract.Create(
            request.NewContractNumber,
            activeContract.EmployeeId,
            activeContract.PositionId,
            activeContract.ContractType,
            activeContract.StartDate,
            activeContract.EndDate,
            activeContract.ProbationMonths,
            activeContract.NoticePeriodDays,
            nextStep.Amount,
            activeContract.AllowancesTotal,
            activeContract.WorkHoursPerWeek,
            activeContract.Clauses,
            activeContract.Version + 1,
            activeContract.Id,
            ContractRevisionType.Amendment,
            nextStep.Id,
            currency: activeContract.Currency);

        newContract.Activate();

        var trackedActiveContract = await contractRepository.GetByIdAsync(activeContract.Id, cancellationToken);
        trackedActiveContract!.MarkSuperseded();
        contractRepository.Update(trackedActiveContract);

        await contractRepository.AddAsync(newContract, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(newContract.Id);
    }
}
