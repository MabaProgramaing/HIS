using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.BusinessUnits.Commands.SetBusinessUnitActive;

public sealed class SetBusinessUnitActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetBusinessUnitActiveCommand, Result>
{
    public async Task<Result> Handle(SetBusinessUnitActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BusinessUnit>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("BusinessUnit.NotFound", $"BusinessUnit '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
