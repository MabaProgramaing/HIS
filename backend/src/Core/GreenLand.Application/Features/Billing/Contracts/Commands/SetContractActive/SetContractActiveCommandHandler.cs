using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Contracts.Commands.SetContractActive;

public sealed class SetContractActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetContractActiveCommand, Result>
{
    public async Task<Result> Handle(SetContractActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Contract>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("Contract.NotFound", $"Contract '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
