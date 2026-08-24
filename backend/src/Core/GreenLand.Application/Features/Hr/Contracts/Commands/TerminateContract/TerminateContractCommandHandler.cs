using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.TerminateContract;

public sealed class TerminateContractCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<TerminateContractCommand, Result>
{
    public async Task<Result> Handle(TerminateContractCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var contract = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        if (contract.Status is not (ContractStatus.Active or ContractStatus.Suspended))
            return Result.Failure(Error.Conflict("Contract.InvalidState", "Only an active or suspended contract can be terminated."));

        if (request.TerminationDate < contract.StartDate)
            return Result.Failure(Error.Validation("Contract.InvalidTerminationDate", "Termination date cannot be before the contract's start date."));

        contract.Terminate(request.TerminationDate, request.Reason);

        repository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
