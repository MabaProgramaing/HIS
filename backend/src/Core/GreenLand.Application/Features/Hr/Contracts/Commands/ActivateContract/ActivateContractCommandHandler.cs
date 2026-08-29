using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.ActivateContract;

/// <summary>
/// Activating a revision (Renewal/Amendment/Replacement) also flips the contract it supersedes to
/// <see cref="ContractStatus.Superseded"/> here, in the same transaction -- the prior version stays
/// authoritative right up until its replacement actually takes effect (spec §19).
/// </summary>
public sealed class ActivateContractCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ActivateContractCommand, Result>
{
    public async Task<Result> Handle(ActivateContractCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var contract = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        if (contract.Status is not (ContractStatus.Draft or ContractStatus.PendingSignature))
            return Result.Failure(Error.Conflict("Contract.NotDraft", "Only a draft or pending-signature contract can be activated."));

        if (contract.SupersedesContractId is not null)
        {
            var supersededContract = await repository.GetByIdAsync(contract.SupersedesContractId.Value, cancellationToken);

            if (supersededContract is not null && supersededContract.Status is ContractStatus.Active or ContractStatus.Suspended)
            {
                supersededContract.MarkSuperseded();
                repository.Update(supersededContract);
            }
        }

        contract.Activate();

        repository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
