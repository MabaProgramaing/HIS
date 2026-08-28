using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.SendContractForSignature;

public sealed class SendContractForSignatureCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SendContractForSignatureCommand, Result>
{
    public async Task<Result> Handle(SendContractForSignatureCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var contract = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        if (contract.Status != ContractStatus.Draft)
            return Result.Failure(Error.Conflict("Contract.NotDraft", "Only a draft contract can be sent for signature."));

        contract.SendForSignature();

        repository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
