using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.SignContractAsHr;

public sealed class SignContractAsHrCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SignContractAsHrCommand, Result>
{
    public async Task<Result> Handle(SignContractAsHrCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var contract = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        contract.SignByHr(request.SignedBy, dateTimeProvider.UtcNow);

        repository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
