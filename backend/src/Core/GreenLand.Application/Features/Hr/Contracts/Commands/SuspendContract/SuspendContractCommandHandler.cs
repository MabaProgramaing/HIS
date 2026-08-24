using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.SuspendContract;

public sealed class SuspendContractCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SuspendContractCommand, Result>
{
    public async Task<Result> Handle(SuspendContractCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var contract = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        if (contract.Status != ContractStatus.Active)
            return Result.Failure(Error.Conflict("Contract.NotActive", "Only an active contract can be suspended."));

        contract.Suspend();

        repository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
