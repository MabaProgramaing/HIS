using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.SignContractAsEmployee;

public sealed class SignContractAsEmployeeCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SignContractAsEmployeeCommand, Result>
{
    public async Task<Result> Handle(SignContractAsEmployeeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmploymentContract>();

        var contract = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (contract is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        contract.SignByEmployee(request.SignedBy, dateTimeProvider.UtcNow);

        repository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
