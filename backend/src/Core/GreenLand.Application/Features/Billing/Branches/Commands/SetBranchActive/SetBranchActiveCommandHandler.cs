using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Branches.Commands.SetBranchActive;

public sealed class SetBranchActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetBranchActiveCommand, Result>
{
    public async Task<Result> Handle(SetBranchActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Branch>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("Branch.NotFound", $"Branch '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
