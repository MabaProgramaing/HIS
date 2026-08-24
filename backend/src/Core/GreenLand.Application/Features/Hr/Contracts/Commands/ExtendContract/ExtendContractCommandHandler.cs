using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.ExtendContract;

public sealed class ExtendContractCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ExtendContractCommand, Result>
{
    public async Task<Result> Handle(ExtendContractCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var contract = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        if (contract.Status != ContractStatus.Active)
            return Result.Failure(Error.Conflict("Contract.NotActive", "Only an active contract can be extended."));

        if (contract.EndDate is null)
            return Result.Failure(Error.Conflict("Contract.NoEndDate", "A contract with no end date does not need extending."));

        if (request.NewEndDate <= contract.EndDate)
            return Result.Failure(Error.Validation("Contract.InvalidNewEndDate", "The new end date must be after the current end date."));

        contract.Extend(request.NewEndDate);

        repository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
