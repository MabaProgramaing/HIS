using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.ReactivateContract;

public sealed class ReactivateContractCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ReactivateContractCommand, Result>
{
    public async Task<Result> Handle(ReactivateContractCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var contract = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        if (contract.Status != ContractStatus.Suspended)
            return Result.Failure(Error.Conflict("Contract.NotSuspended", "Only a suspended contract can be reactivated."));

        contract.Reactivate();

        repository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
