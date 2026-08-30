using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.ReviseContract;

public sealed class ReviseContractCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ReviseContractCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReviseContractCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var priorContract = await repository.GetByIdAsync(request.ContractId, cancellationToken);

        if (priorContract is null)
            return Result.Failure<Guid>(Error.NotFound("Contract.NotFound", $"Contract '{request.ContractId}' was not found."));

        if (priorContract.Status is not (ContractStatus.Active or ContractStatus.Suspended))
            return Result.Failure<Guid>(Error.Conflict("Contract.InvalidState", "Only an active or suspended contract can be revised."));

        var newNumber = request.NewContractNumber.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new ContractByNumberSpec(newNumber), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Contract.NumberTaken", $"Contract number '{newNumber}' is already in use."));

        var revisedContract = EmploymentContract.Create(
            request.NewContractNumber,
            priorContract.EmployeeId,
            priorContract.PositionId,
            request.ContractType,
            request.StartDate,
            request.EndDate,
            request.ProbationMonths,
            request.NoticePeriodDays,
            request.BaseSalary,
            request.AllowancesTotal,
            request.WorkHoursPerWeek,
            request.Clauses,
            priorContract.Version + 1,
            priorContract.Id,
            request.RevisionType,
            request.SalaryStepId,
            currency: priorContract.Currency);

        await repository.AddAsync(revisedContract, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(revisedContract.Id);
    }
}
