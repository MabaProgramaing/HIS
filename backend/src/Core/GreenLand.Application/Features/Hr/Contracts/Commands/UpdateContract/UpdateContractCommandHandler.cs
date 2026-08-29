using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.UpdateContract;

public sealed class UpdateContractCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateContractCommand, Result>
{
    public async Task<Result> Handle(UpdateContractCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var contract = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        if (contract.Status != ContractStatus.Draft)
            return Result.Failure(Error.Conflict("Contract.NotDraft", "Only a draft contract's terms can be edited directly."));

        contract.UpdateDraftTerms(
            request.ContractType,
            request.StartDate,
            request.EndDate,
            request.ProbationMonths,
            request.NoticePeriodDays,
            request.BaseSalary,
            request.AllowancesTotal,
            request.WorkHoursPerWeek,
            request.Clauses,
            request.Currency);

        repository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
